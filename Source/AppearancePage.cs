namespace VpnZapretSwitch;

internal sealed class AppearancePage : AstraCanvas
{
    internal AppearancePage(bool persist = true)
    {
        Dock = DockStyle.Fill; BackColor = Astra.Background; Size = new Size(610, 610); MinimumSize = new Size(0, 610);
        var title = Astra.Label("Темы", 24, style: FontStyle.Bold); Controls.Add(title);
        var hint = Astra.Label("Цвета всего приложения меняются сразу и сохраняются автоматически.", 10, Astra.Muted);
        hint.AutoSize = false; hint.SetBounds(0, 52, 570, 48); hint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; Controls.Add(hint);
        var choices = new AstraFlowPanel { Location = new Point(0, 112), Size = new Size(570, 350), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, WrapContents = true };
        var status = Astra.Label("", 10, Astra.Muted); status.AutoSize = false; status.SetBounds(0, 486, 570, 70); status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        foreach (var palette in AstraThemes.All)
        {
            var button = new AstraButton { Text = palette.Name, AccessibleName = "Тема " + palette.Name, Size = new Size(248, 74), Margin = new Padding(0, 0, 12, 12), Kind = palette.Key == AstraThemes.Current.Key ? ButtonKind.Primary : ButtonKind.Secondary };
            button.Click += (_, _) =>
            {
                try
                {
                    AstraThemes.Apply(palette.Key, save: persist);
                    foreach (AstraButton item in choices.Controls) { item.Kind = ReferenceEquals(item, button) ? ButtonKind.Primary : ButtonKind.Secondary; item.Invalidate(); }
                    status.Text = "Выбрана тема: " + palette.Name; status.ForeColor = Astra.Green;
                }
                catch (Exception ex) { status.Text = "Не удалось сохранить тему: " + ex.Message; status.ForeColor = Astra.Red; }
            };
            choices.Controls.Add(button);
        }
        Controls.Add(choices); Controls.Add(status);
    }
}

internal sealed class AstraGeneralSettings : AstraCanvas
{
    internal AstraGeneralSettings(Panel connection, bool persist = true)
    {
        Dock = DockStyle.Fill; BackColor = Astra.Background;
        var navigation = new AstraFlowPanel { Dock = DockStyle.Top, Height = 48, WrapContents = false, Margin = Padding.Empty };
        var host = new AstraCanvas { Dock = DockStyle.Fill, BackColor = Astra.Background };
        var appearance = new AstraScrollHost(new AppearancePage(persist), Astra.Background) { Visible = false };
        host.Controls.Add(connection); host.Controls.Add(appearance); connection.Visible = true;
        var connectionButton = new AstraButton { Text = "Подключение", Kind = ButtonKind.Primary, Size = new Size(174, 36), Margin = new Padding(0,0,10,0) };
        var themeButton = new AstraButton { Text = "Темы", Size = new Size(130, 36) };
        void Select(bool themes)
        {
            if (themeButton.Kind == (themes ? ButtonKind.Primary : ButtonKind.Secondary)) return;
            AstraTransitions.Change(host, () => { connection.Visible = !themes; appearance.Visible = themes; (themes ? appearance : connection).BringToFront(); });
            themeButton.Kind = themes ? ButtonKind.Primary : ButtonKind.Secondary; connectionButton.Kind = themes ? ButtonKind.Secondary : ButtonKind.Primary;
            themeButton.Invalidate(); connectionButton.Invalidate();
        }
        connectionButton.Click += (_, _) => Select(false); themeButton.Click += (_, _) => Select(true);
        navigation.Controls.AddRange([connectionButton, themeButton]); Controls.Add(host); Controls.Add(navigation);
    }
}
