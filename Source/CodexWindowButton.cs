using System.IO.Pipes;
using System.Security.Principal;

namespace VpnZapretSwitch;

internal static class CodexWindowButton
{
    internal static void Attach(AstraButton button, Label status, string helper, Action layout)
    {
        CancellationTokenSource? active = null;
        button.Text = "Запустить 5 ч";
        button.AccessibleName = "Отправить один запрос каждому доступному профилю CLI с новым окном 5 ч";
        var hint = new ToolTip();
        hint.SetToolTip(button,"Сразу отправит короткие запросы. Возможен расход лимитов и платных кредитов.");
        button.Disposed += (_, _) => { active?.Cancel(); hint.Dispose(); };
        button.Click += async (_, _) =>
        {
            if (active != null)
            {
                active.Cancel();
                button.Enabled = false;
                return;
            }
            using var cancel = new CancellationTokenSource();
            active = cancel;
            button.Text = "Остановить";
            void Report(string line)
            {
                status.Text = line;
                layout();
            }
            try
            {
                Report("Проверяем профили CLI…");
                if (!File.Exists(helper)) throw new FileNotFoundException();
                string key = Guid.NewGuid().ToString("N");
                using var channel = new NamedPipeClientStream(".", "HonestlyTUN.Usage." + key, PipeDirection.InOut,
                    PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous);
                var start = new System.Diagnostics.ProcessStartInfo(helper) { UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(helper)! };
                start.ArgumentList.Add("--usage-queue");
                start.ArgumentList.Add(key);
                using var helperProcess = System.Diagnostics.Process.Start(start) ?? throw new IOException();
                await channel.ConnectAsync(16000,cancel.Token);
                await channel.WriteAsync(new byte[]{1},cancel.Token);
                using var reader = new StreamReader(channel);
                while (true)
                {
                    var line = await reader.ReadLineAsync(cancel.Token);
                    if (button.IsDisposed) return;
                    if (line == null) throw new IOException();
                    if (line.StartsWith("done ",StringComparison.Ordinal))
                    {
                        Report(line[5..]);
                        break;
                    }
                    Report(line);
                }
            }
            catch(OperationCanceledException)
            {
                if (!button.IsDisposed) Report("Очередь остановлена. Уже отправленные запросы могут учитываться в расходе.");
            }
            catch(Exception e) when (e is IOException or TimeoutException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
            {
                if (!button.IsDisposed) Report("Проверьте установку HonestlyCodex.exe и возможность запуска без прав администратора.");
            }
            finally
            {
                active=null;
                if (!button.IsDisposed) { button.Text="Запустить 5 ч"; button.Enabled=true; layout(); }
            }
        };
    }
}