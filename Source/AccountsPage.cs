namespace VpnZapretSwitch;

internal sealed class AccountsPage : Panel
{
    internal AccountsPage()
    {
        Dock = DockStyle.Fill;
        BackColor = Astra.Background;
        var page = new AstraCanvas { Dock = DockStyle.Fill, BackColor = Astra.Background };
        var title = Astra.Label("Аккаунты", 24, style: FontStyle.Bold);
        var hint = Astra.Label("Codex открывается отдельно, без прав администратора.", 10, Astra.Muted);
        hint.Location = new Point(0, 49);
        page.Controls.Add(title);
        page.Controls.Add(hint);
        var sites = new[] {
            ("Epic Games", "https://www.epicgames.com/id/login"),
            ("Roblox", "https://www.roblox.com/login"),
            ("Codex", "Запустите HonestlyCodex.exe для входа и лимитов")
        };
        int y = 92;
        foreach (var (name, url) in sites)
        {
            var card = new AstraPanel { Location = new Point(0, y), Size = new Size(540, 100) };
            var label = Astra.Label(name, 14, style: FontStyle.Bold);
            label.Location = new Point(20, 17);
            var address = Astra.Label(url, 10, Astra.Muted);
            address.Location = new Point(20, 55);
            var copy = new AstraButton { Text = "Копировать", AccessibleName = "Копировать адрес " + name,
                Kind = ButtonKind.Tinted, Size = new Size(140, 38), Location = new Point(380, 31),
                Anchor = AnchorStyles.Top | AnchorStyles.Right };
            if (name == "Codex")
            {
                card.Height = 156;
                y += 56;
                address.AutoSize = false;
                address.SetBounds(20,51,card.Width-40,47);
                address.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
                address.Text = "Один запрос на свободный профиль CLI. Возможен расход платных кредитов.";
                copy.Location = new Point(180,103);
                copy.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                var direct = new AstraButton { Location = new Point(20,103), Size = new Size(148,38), Kind = ButtonKind.Tinted };
                CodexWindowButton.Attach(direct, address, Path.Combine(AppContext.BaseDirectory, "HonestlyCodex.exe"), () => card.Invalidate());
                card.Controls.Add(direct);
                copy.Text = "Профили";
                copy.AccessibleName = "Профили Codex";
                copy.Click += (_, _) =>
                {
                    try { AppWindows.Launch(Path.Combine(AppContext.BaseDirectory, "HonestlyCodex.exe")); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                        or System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception)
                    {
                        address.Text = "Откройте App\\HonestlyCodex.exe для входа.";
                    }
                };
            }
            else copy.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(url);
                    foreach (var button in page.Controls.OfType<AstraPanel>().SelectMany(c => c.Controls.OfType<AstraButton>()))
                        if (button.AccessibleName?.StartsWith("Копировать адрес ") == true) button.Text = button == copy ? "Скопировано" : "Копировать";
                }
                catch (System.Runtime.InteropServices.ExternalException) { copy.Text = "Повторить"; }
            };
            card.Controls.AddRange([label, address, copy]);
            page.Controls.Add(card);
            y += 114;
        }
        page.MinimumSize = new Size(0, y);
        page.SizeChanged += (_, _) =>
        {
            foreach (var card in page.Controls.OfType<AstraPanel>()) card.Width = Math.Max(1, page.ClientSize.Width);
        };
        Controls.Add(new AstraScrollHost(page, Astra.Background));
    }
}
