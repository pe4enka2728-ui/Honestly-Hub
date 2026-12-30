using System.Security.Cryptography;
using System.Text;

namespace VpnZapretSwitch;

internal sealed record CliFromCard(string Key, string Hash)
{
    internal static CliFromCard? Parse(string[] args)
    {
        int i = Array.IndexOf(args, "--open-cli");
        if (i < 0 || args.Length != i + 3 || !Guid.TryParseExact(args[i + 1], "N", out var key)) return null;
        string hash = args[i + 2];
        if (hash.Length != 64 || !hash.All(Uri.IsHexDigit)) return null;
        return new(key.ToString("N"), hash.ToUpperInvariant());
    }

    private bool Matches(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var bytes = Encoding.UTF8.GetBytes(email.Trim().ToUpperInvariant());
        return Convert.ToHexString(SHA256.HashData(bytes)) == Hash;
    }

    private async Task<Profile> ResolveAsync(Form owner, Label status, CancellationToken stop)
    {
        Profile[] homes = Profile.All().OrderByDescending(p => p.Id == Key).ToArray();
        Profile? vacant = null;
        foreach (var home in homes)
        {
            stop.ThrowIfCancellationRequested();
            try
            {
                var account = await CodexClient.Read(home, false, stop, identityOnly: true);
                if (Matches(account.Email)) return home;
                if (home.Id == Key && account.Email == null) vacant = home;
            }
            catch (Exception e) when (e is IOException or ApplicationException or System.Text.Json.JsonException)
            {
                if (home.Id == Key || e is FileNotFoundException) throw;
            }
        }
        stop.ThrowIfCancellationRequested();
        if (MessageBox.Show(owner, "Для этого аккаунта нужен отдельный вход в Codex CLI. В браузере выберите почту с карточки. Продолжить?",
            "Вход в Codex CLI", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            throw new OperationCanceledException();
        status.Text = "Завершите вход в браузере…";
        var profile = vacant ?? (homes.Any(p => p.Id == Key) ? Profile.Create() : NewHome());
        var signedIn = await CodexClient.Read(profile, true, stop, identityOnly: true);
        if (!Matches(signedIn.Email))
            throw new ApplicationException("Адрес входа отличается от выбранной карточки. Запуск отменён.");
        return profile;
    }

    private Profile NewHome()
    {
        var path = Path.Combine(Profile.Root, Key);
        var directory = Directory.CreateDirectory(path);
        if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint) || directory.EnumerateFileSystemInfos().Any())
            throw new IOException("Папка профиля занята.");
        return new(Key, directory.FullName);
    }

    internal int Run()
    {
        using var owner = new Form
        {
            Text = "Codex CLI · Honestly TUN", StartPosition = FormStartPosition.CenterScreen,
            BackColor = Astra.Background, ClientSize = new Size(440, 104),
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false
        };
        var status = Astra.Label("Проверяем выбранный аккаунт Codex…", 11, Astra.Text);
        status.Location = new Point(20, 15);
        var cancel = new AstraButton { Text = "Отмена", Location = new Point(296, 54), Size = new Size(120, 34) };
        owner.Controls.AddRange([status, cancel]);
        using var stop = new CancellationTokenSource();
        cancel.Click += (_, _) => owner.Close();
        owner.FormClosing += (_, _) => stop.Cancel();
        owner.Shown += async (_, _) =>
        {
            try
            {
                using var dialog = new FolderBrowserDialog
                {
                    Description = "Codex CLI · Выберите папку проекта",
                    UseDescriptionForTitle = true,
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                };
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                var profile = await ResolveAsync(owner, status, stop.Token);
                stop.Token.ThrowIfCancellationRequested();
                CodexClient.OpenCli(profile, dialog.SelectedPath);
            }
            catch (OperationCanceledException)
            {
                if (!stop.IsCancellationRequested) MessageBox.Show(owner, "Время ожидания Codex истекло.", "Codex CLI");
            }
            catch (Exception e)
            {
                if (!owner.IsDisposed) MessageBox.Show(owner, e is FileNotFoundException ?
                    "Установите Codex CLI для Windows или обновите настольный клиент." :
                    e is ApplicationException ? e.Message : "Не удалось открыть CLI. Проверьте папку проекта и подключение к Codex.", "Codex CLI");
            }
            finally { if (!owner.IsDisposed) owner.Close(); }
        };
        Application.Run(owner);
        return 0;
    }
}