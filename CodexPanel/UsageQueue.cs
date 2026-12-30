using System.IO.Pipes;

namespace VpnZapretSwitch;

internal static class UsageQueue
{
    internal static string SkipReason(Snapshot snap, HashSet<string> seen, DateTimeOffset now)
    {
        var before = snap.Usage.Windows.FirstOrDefault(w => w.FiveHours);
        if (string.IsNullOrWhiteSpace(snap.Email) || before == null || snap.Usage.Error != null)
            return "Нет данных для запуска";
        if (before.Remaining < 100 && before.Reset > now) return "Окно уже активно";
        if (before.Remaining < 100 && before.Reset == null) return "Неизвестно время сброса";
        if (snap.Usage.Windows.Any(w => w.Remaining <= 0 && w.Reset > now)) return "Лимит исчерпан";
        return seen.Add(snap.Email.Trim()) ? "" : "Повтор профиля";
    }

    internal static async Task<int> Run(string key)
    {
        using var pipe = new NamedPipeServerStream("HonestlyTUN.Usage." + key, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            await pipe.WaitForConnectionAsync(stop.Token);
            var buffer = new byte[1];
            if (await pipe.ReadAsync(buffer,stop.Token) != 1 || buffer[0] != 1) return 1;
            stop.CancelAfter(Timeout.Infinite);
            using var writer = new StreamWriter(pipe, new System.Text.UTF8Encoding(false), leaveOpen:true) {AutoFlush=true};
            using var guard = new Semaphore(1,1,@"Local\HonestlyTUN.CodexWindowQueue");
            if (!guard.WaitOne(0))
            {
                await writer.WriteLineAsync("done Проверка уже выполняется в другом окне.");
                return 0;
            }
            try
            {
                var watch = WatchDisconnect(pipe,stop);
                try { await RunProfiles(writer, stop.Token); }
                finally { stop.Cancel(); await watch; }
            }
            finally { guard.Release(); }
            return 0;
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException or TimeoutException) { return 1; }
    }

    private static async Task WatchDisconnect(Stream stream, CancellationTokenSource stop)
    {
        try { _ = await stream.ReadAsync(new byte[1],stop.Token); }
        catch(Exception e) when (e is IOException or OperationCanceledException) { }
        finally { stop.Cancel(); }
    }

    private static async Task RunProfiles(TextWriter report, CancellationToken token)
    {
        var profiles = Profile.All().ToArray();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int sent=0, confirmed=0, skipped=0, failed=0, index=0;
        foreach (var profile in profiles)
        {
            token.ThrowIfCancellationRequested();
            await report.WriteLineAsync($"Профиль {++index} из {profiles.Length} · отправлено {sent} · пропущено {skipped} · ошибок {failed}");
            try
            {
                var snap = await CodexClient.Read(profile,false,token);
                if (SkipReason(snap,seen,DateTimeOffset.Now).Length > 0) { skipped++; continue; }
                var before = snap.Usage.Windows.First(w => w.FiveHours);
                token.ThrowIfCancellationRequested();
                await CodexClient.StartWindow(profile,token);
                sent++;
                foreach (int delay in new[] {1500,3500})
                {
                    await Task.Delay(delay,token);
                    var current = await CodexClient.Read(profile,false,token);
                    var after = current.Usage.Windows.FirstOrDefault(w => w.FiveHours);
                    if (after is {Reset: { } reset} && reset > DateTimeOffset.Now &&
                        (after.Remaining < 100 || reset != before.Reset))
                    {
                        confirmed++;
                        break;
                    }
                }
            }
            catch (FileNotFoundException)
            {
                await report.WriteLineAsync("done Установите Codex CLI для Windows.");
                return;
            }
            catch (Exception e) when (!token.IsCancellationRequested && e is IOException or ApplicationException
                or OperationCanceledException or UnauthorizedAccessException or System.Text.Json.JsonException
                or System.ComponentModel.Win32Exception or InvalidOperationException or KeyNotFoundException)
            {
                failed++;
            }
        }
        string summary = $"Запросов выполнено {sent} · окон подтверждено {confirmed} · пропущено {skipped} · ошибок {failed}";
        if (sent == 0) summary += ". Проверьте входы CLI и время сброса.";
        await report.WriteLineAsync("done "+summary);
    }
}