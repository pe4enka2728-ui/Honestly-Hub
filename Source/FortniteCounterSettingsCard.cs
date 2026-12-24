namespace VpnZapretSwitch;

internal sealed class FortniteCounterSettingsCard : AstraPanel
{
    private readonly System.Windows.Forms.Timer refresh = new() { Interval = 1000 };
    private readonly Label count = Astra.Label("0", 20, Astra.Accent, FontStyle.Bold);
    private readonly Label status = Astra.Label("", 9, Astra.Muted);
    private readonly AstraButton enabled = new() { Size = new Size(172, 32) };
    private readonly AstraButton binding = new() { Size = new Size(245, 32) };
    private readonly AstraButton foreground = new() { Size = new Size(220, 32) };
    private readonly AstraButton move = new() { Name = "MoveFortniteCounter", Size = new Size(145, 31) };
    private readonly NumericUpDown petSize = new() { Minimum = 120, Maximum = 480, Increment = 20, Width = 75 };
    private readonly AstraComboBox corner = new() { Width = 178, Height = 30 };
    private PetCounterBinding chosen;
    private bool enabledValue, foregroundValue;
    internal FortniteCounterSettingsCard()
    {
        Name = "FortniteCounterSettings"; Fill = Astra.Surface; Radius = 14; Height = 330;
        var config = FortnitePetCounter.Shared.Configuration;
        chosen = config.Binding; enabledValue = config.Enabled; foregroundValue = config.OnlyInFortnite;
        petSize.Value = config.PetSize;
        corner.Items.AddRange(["Справа внизу", "Слева внизу", "Справа вверху", "Слева вверху"]); corner.SelectedIndex = config.Corner;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(16, 12, 16, 12), BackColor = Color.Transparent };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var heading = new AstraLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        heading.Controls.Add(Astra.Label("Fortnite · Счётчик сундуков", 11, Astra.Text, FontStyle.Bold)); heading.Controls.Add(count);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); layout.Controls.Add(heading, 0, 0);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27)); layout.Controls.Add(Astra.Label("Питомец садится и считает, когда Fortnite запущен.", 9, Astra.Muted), 0, 1);
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, BackColor = Color.Transparent };
        row.Controls.Add(enabled); row.Controls.Add(binding); row.Controls.Add(foreground);
        foreach (Control item in row.Controls) item.Margin = new Padding(0, 0, 8, 7);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 77)); layout.Controls.Add(row, 0, 2);
        var placement = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, BackColor = Color.Transparent };
        var sizeLabel = Astra.Label("Размер питомца:", 9, Astra.Muted); sizeLabel.Margin = new Padding(0, 5, 8, 0);
        placement.Controls.Add(sizeLabel); placement.Controls.Add(petSize); placement.Controls.Add(corner);
        var save = new AstraButton { Name = "SaveFortniteCounter", Text = "Сохранить", Kind = ButtonKind.Primary, Size = new Size(112, 31) };
        placement.Controls.Add(save);
        foreach (Control item in placement.Controls) if (!ReferenceEquals(item, sizeLabel)) item.Margin = new Padding(0, 0, 10, 0);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); layout.Controls.Add(placement, 0, 3);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, BackColor = Color.Transparent };
        var preview = new AstraButton { Name = "PreviewFortniteCounter", Text = "Предпросмотр · 10 сек.", Size = new Size(188, 31) };
        var plus = new AstraButton { Name = "IncrementFortniteCounter", Text = "+1", Size = new Size(54, 31) };
        var minus = new AstraButton { Text = "−1", Size = new Size(54, 31) };
        var reset = new AstraButton { Name = "ResetFortniteCounter", Text = "Сбросить", Size = new Size(100, 31) };
        var toCorner = new AstraButton { Name = "ResetFortnitePosition", Text = "В угол", Size = new Size(84, 31) };
        actions.Controls.Add(preview); actions.Controls.Add(plus); actions.Controls.Add(minus); actions.Controls.Add(reset); actions.Controls.Add(move); actions.Controls.Add(toCorner);
        foreach (Control item in actions.Controls) item.Margin = new Padding(0, 0, 8, 0);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 78)); layout.Controls.Add(actions, 0, 4);
        status.Dock = DockStyle.Fill; status.AutoSize = false;
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.Controls.Add(status, 0, 5);
        Controls.Add(layout);
        enabled.Click += (_, _) => { enabledValue = !enabledValue; Save(); };
        foreground.Click += (_, _) => { foregroundValue = !foregroundValue; Save(); };
        binding.Click += (_, _) =>
        {
            var service = FortnitePetCounter.Shared; service.IsCapturing = true;
            try
            {
                using var capture = new PetCounterBindingDialog();
                if (capture.ShowDialog(FindForm()) == DialogResult.OK && capture.Binding is { } value) { chosen = value; Save(); }
            }
            finally { service.IsCapturing = false; }
        };
        save.Click += (_, _) => Save();
        preview.Click += (_, _) => { if (Save()) FortnitePetCounter.Shared.Preview(); };
        plus.Click += (_, _) => { FortnitePetCounter.Shared.Adjust(1); FortnitePetCounter.Shared.Flush(); RefreshState(); };
        minus.Click += (_, _) => { FortnitePetCounter.Shared.Adjust(-1); FortnitePetCounter.Shared.Flush(); RefreshState(); };
        reset.Click += (_, _) => { FortnitePetCounter.Shared.Reset(); RefreshState(); };
        move.Click += (_, _) => { if (Save()) { FortnitePetCounter.Shared.SetPositionLocked(!FortnitePetCounter.Shared.Configuration.PositionLocked); RefreshState(); } };
        toCorner.Click += (_, _) => { FortnitePetCounter.Shared.ResetPosition(); RefreshState(); };
        refresh.Tick += (_, _) => RefreshState();
        VisibleChanged += (_, _) => refresh.Enabled = Visible;
        RefreshState();
    }
    private bool Save()
    {
        try
        {
            FortnitePetCounter.Shared.Apply(enabledValue, foregroundValue, chosen, (int)petSize.Value, Math.Max(0, corner.SelectedIndex));
            RefreshState(); return true;
        }
        catch (Exception ex) { status.Text = "Не удалось сохранить: " + ex.Message; status.ForeColor = Astra.Red; return false; }
    }
    private void RefreshState()
    {
        count.Text = FortnitePetCounter.Shared.Configuration.Count.ToString("N0");
        enabled.Text = enabledValue ? "Режим Fortnite: включён" : "Режим Fortnite: выключен";
        enabled.Kind = enabledValue ? ButtonKind.Primary : ButtonKind.Secondary;
        binding.Text = "+1: " + chosen.Display;
        foreground.Text = foregroundValue ? "Бинд: только в игре" : "Бинд: при открытой игре";
        move.Text = FortnitePetCounter.Shared.Configuration.PositionLocked ? "Переместить" : "Зафиксировать";
        move.Kind = FortnitePetCounter.Shared.Configuration.PositionLocked ? ButtonKind.Secondary : ButtonKind.Primary;
        status.Text = FortnitePetCounter.Shared.Status; status.ForeColor = Astra.Muted;
    }
    protected override void Dispose(bool disposing) { if (disposing) refresh.Dispose(); base.Dispose(disposing); }
}

internal sealed class PetCounterBindingDialog : Form
{
    private readonly System.Windows.Forms.Timer capture = new() { Interval = 16 };
    private bool ready;
    private int pendingModifier;
    private readonly AstraButton cancel = new() { Text = "Отмена", Kind = ButtonKind.Quiet, Size = new Size(110, 34) };
    internal PetCounterBinding? Binding { get; private set; }
    internal PetCounterBindingDialog()
    {
        Text = "Кнопка счётчика"; Icon = HonestlyBrand.LoadIcon();
        Font = new Font("Segoe UI", 10); ForeColor = Astra.Text; BackColor = Astra.Background;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(590, 250); Padding = new Padding(12);
        var body = new AstraLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(20) };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); body.Controls.Add(Astra.Label("Нажмите нужную кнопку", 16, Astra.Text, FontStyle.Bold));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        body.Controls.Add(new Label { Text = "Клавиатура, сочетание с Ctrl / Shift / Alt / Win\nили кнопка мыши, включая Mouse 4 и Mouse 5.", AutoSize = true, ForeColor = Astra.Muted });
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); body.Controls.Add(Astra.Label("Отпустите зажатые кнопки перед назначением.", 9, Astra.Muted));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); body.Controls.Add(cancel);
        Controls.Add(body); Controls.Add(new AstraTitleBar(this));
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        capture.Tick += (_, _) => Poll(); Shown += (_, _) => capture.Start();
    }
    private void Poll()
    {
        if (!ContainsFocus) return;
        bool Down(int key) => PetCounterNative.Down(key);
        var down = Enumerable.Range(1, 254).Where(Down).ToArray();
        if (!ready) { if (down.Length == 0) ready = true; return; }
        if (Down(1) && cancel.RectangleToScreen(cancel.ClientRectangle).Contains(Cursor.Position)) return;
        int key = down.FirstOrDefault(value => !PetCounterBinding.IsModifier(value));
        if (key > 0)
        { Complete(new(key, Down(17), Down(16), Down(18), Down(91) || Down(92))); return; }
        if (pendingModifier != 0 && !Down(pendingModifier)) { Complete(new(pendingModifier)); return; }
        pendingModifier = Down(17) ? 17 : Down(16) ? 16 : Down(18) ? 18 : Down(91) ? 91 : Down(92) ? 92 : 0;
    }
    private void Complete(PetCounterBinding value) { Binding = value; DialogResult = DialogResult.OK; Close(); }
    protected override void Dispose(bool disposing) { if (disposing) capture.Dispose(); base.Dispose(disposing); }
}
