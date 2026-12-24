using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace VpnZapretSwitch;

internal static class Astra
{
    public static Color Background => AstraThemes.Current.Background;
    public static Color Sidebar => AstraThemes.Current.Sidebar;
    public static Color Surface => AstraThemes.Current.Surface;
    public static Color ActiveSurface => AstraThemes.Current.ActiveSurface;
    public static Color Input => AstraThemes.Current.Input;
    public static Color Border => AstraThemes.Current.Border;
    public static Color Text => AstraThemes.Current.Text;
    public static Color Muted => AstraThemes.Current.Muted;
    public static Color Accent => AstraThemes.Current.Accent;
    public static Color AccentTint => AstraThemes.Current.AccentTint;
    public static readonly Color Green = Color.FromArgb(133, 217, 177);
    public static readonly Color Amber = Color.FromArgb(245, 198, 129);
    public static readonly Color Red = Color.FromArgb(245, 157, 169);

    public static Color Mix(Color a, Color b, double amount) => Color.FromArgb(
        (int)Math.Round(a.R + (b.R-a.R)*amount), (int)Math.Round(a.G + (b.G-a.G)*amount), (int)Math.Round(a.B + (b.B-a.B)*amount));

    public static GraphicsPath Round(RectangleF bounds, float radius)
    {
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Label Label(string text, float size = 10, Color? color = null, FontStyle style = FontStyle.Regular) => new()
    {
        Text = text, ForeColor = color ?? Text, BackColor = Color.Transparent,
        Font = new Font("Segoe UI", size, style), AutoSize = true, Margin = Padding.Empty
    };

    public static Color Backdrop(Control? control)
    {
        for (var current = control; current is not null; current = current.Parent)
        {
            if (current is AstraPanel panel) return panel.Fill;
            if (current is AstraStatusCard card) return card.Fill;
            if (current.BackColor.A == 255) return current.BackColor;
        }
        return Background;
    }
}

internal sealed class AstraLayoutPanel : TableLayoutPanel
{
    public AstraLayoutPanel() { DoubleBuffered = true; SetStyle(ControlStyles.ResizeRedraw, true); }
}
internal sealed class AstraFlowPanel : FlowLayoutPanel
{
    public AstraFlowPanel() { DoubleBuffered = true; SetStyle(ControlStyles.ResizeRedraw, true); }
}
internal class AstraCanvas : Panel
{
    public AstraCanvas() { DoubleBuffered = true; SetStyle(ControlStyles.ResizeRedraw, true); }
}

internal sealed class AstraCheckBox : CheckBox
{
    internal AstraCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Astra.Backdrop(Parent)); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float scale=DeviceDpi/96f, size=15*scale, left=2*scale, top=(Height-size)/2;
        using var path=Astra.Round(new RectangleF(left,top,size,size),3*scale);
        using var fill=new SolidBrush(Checked ? (Enabled ? Astra.Accent : Astra.Border) : Astra.Input);
        using var pen=new Pen(Focused ? Astra.Accent : Astra.Muted,Math.Max(1,scale));
        e.Graphics.FillPath(fill,path); e.Graphics.DrawPath(pen,path);
        if (Checked)
        {
            using var mark=new Pen(Enabled ? Astra.Background : Astra.Muted,1.8f*scale) { StartCap=LineCap.Round, EndCap=LineCap.Round };
            e.Graphics.DrawLines(mark,[new PointF(left+3*scale,top+8*scale),new PointF(left+6*scale,top+11*scale),new PointF(left+12*scale,top+4*scale)]);
        }
        var text=new Rectangle((int)(25*scale),0,Math.Max(1,Width-(int)(27*scale)),Height);
        TextRenderer.DrawText(e.Graphics,Text,Font,text,Enabled ? Astra.Text : Astra.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform);
    }
}

internal class AstraPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Fill { get; set; } = Astra.Surface;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Stroke { get; set; } = Astra.Border;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 16;

    public AstraPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Astra.Round(new RectangleF(.5f, .5f, Width - 1, Height - 1), Radius * DeviceDpi / 96f);
        using var brush = new SolidBrush(Fill);
        using var pen = new Pen(Stroke);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var fill = new SolidBrush(Astra.Backdrop(Parent));
        e.Graphics.FillRectangle(fill, ClientRectangle);
    }
}

internal enum ButtonKind { Primary, Secondary, Quiet, Navigation, Caption, Tinted }
internal enum NavigationIcon { None, Overview, Settings, Journal, Applications, Pets, Accounts }

internal sealed class AstraButton : Control, IButtonControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonKind Kind { get; set; } = ButtonKind.Secondary;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public NavigationIcon Icon { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => selected;
        set { if (selected == value) return; selected = value; Animate(); }
    }
    private System.Windows.Forms.Timer? motion;
    private long started;
    private (float hover, float press, float active) from, current, target;
    private void Animate()
    {
        if (IsDisposed || Disposing) return;
        target = (Enabled && hovered ? 1f : 0f, Enabled && pressed ? 1f : 0f, selected ? 1f : 0f);
        if (!Visible || !IsHandleCreated || !Enabled || !AstraTransitions.AnimationsEnabled() || current == target)
        {
            motion?.Stop();
            current = target;
            Invalidate();
            return;
        }
        from = current;
        started = Environment.TickCount64;
        if (motion is null)
        {
            motion = new System.Windows.Forms.Timer { Interval = 15 };
            motion.Tick += (_, _) =>
            {
                long time = Environment.TickCount64 - started;
                float Tween(float a, float b, int ms) => a + (b-a) * (float)AstraTransitions.Ease((double)time / ms);
                current = (Tween(from.hover,target.hover,145), Tween(from.press,target.press,pressed ? 75 : 150),
                    Tween(from.active,target.active,190));
                if (time >= 190 || current == target) { current = target; motion.Stop(); }
                Invalidate();
            };
        }
        motion.Start();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { motion?.Dispose(); motion = null; }
        base.Dispose(disposing);
    }
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) { hovered = pressed = false; Animate(); }
        base.OnVisibleChanged(e);
    }
    private bool selected;
    private bool hovered;
    private bool pressed;
    [DefaultValue(DialogResult.None)]
    public DialogResult DialogResult { get; set; }

    public AstraButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick | ControlStyles.Opaque, true);
        BackColor = Astra.Background;
        ForeColor = Astra.Text;
        Font = new Font("Segoe UI", 10, FontStyle.Regular);
        Cursor = Cursors.Hand;
        Height = 44;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
    }

    public void NotifyDefault(bool value) { Invalidate(); }
    public void PerformClick() { if (Enabled && Visible) OnClick(EventArgs.Empty); }
    protected override void OnClick(EventArgs e)
    {
        if (!Enabled) return;
        base.OnClick(e);
        if (DialogResult != DialogResult.None && FindForm() is { } form) form.DialogResult = DialogResult;
    }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); pressed = true; Animate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Animate(); base.OnMouseUp(e); }
    protected override void OnMouseCaptureChanged(EventArgs e) { pressed = false; Animate(); base.OnMouseCaptureChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { pressed = false; Animate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) { pressed = true; Animate(); e.Handled = true; e.SuppressKeyPress = true; }
        base.OnKeyDown(e);
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            bool click = pressed; pressed = false; Animate();
            if (click) PerformClick();
            e.Handled = true;
        }
        base.OnKeyUp(e);
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Animate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; Animate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) pressed = hovered = false; Animate(); base.OnEnabledChanged(e); }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var fill = new SolidBrush(Astra.Backdrop(Parent));
        e.Graphics.FillRectangle(fill, ClientRectangle);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var backdrop = new SolidBrush(Astra.Backdrop(Parent))) g.FillRectangle(backdrop, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Width < 5 || Height < 5) return;
        float dpi = DeviceDpi / 96f;
        var (hot, down, active) = current;
        Color bg = Astra.Backdrop(Parent);
        Color fill = Kind switch
        {
            ButtonKind.Primary => Enabled ? Astra.Mix(Astra.Accent, Color.White, .23 * hot) : Astra.Border,
            ButtonKind.Tinted => Astra.Mix(Astra.AccentTint, Astra.Accent, .15 * hot),
            ButtonKind.Navigation => Astra.Mix(Astra.Mix(bg, Astra.Input, hot), Astra.AccentTint, active),
            ButtonKind.Quiet or ButtonKind.Caption => Astra.Mix(bg, Astra.Accent, .11 * hot),
            _ => Astra.Mix(Astra.Input, Astra.Accent, .105 * hot)
        };
        Color ink = !Enabled ? Astra.Muted : Kind switch
        {
            ButtonKind.Primary => Color.FromArgb(25, 22, 38),
            ButtonKind.Navigation => Astra.Mix(Astra.Mix(Astra.Text, Astra.Muted, .28 * (1-hot)), Astra.Accent, active),
            ButtonKind.Tinted => Astra.Accent,
            _ => Astra.Text
        };
        if (Kind == ButtonKind.Caption && Text == "×") fill = Astra.Mix(bg, Color.FromArgb(172, 53, 78), hot);
        fill = Astra.Mix(fill, Astra.Background, .16 * down);
        float inset = Math.Min(Math.Min(Width, Height) / 5f, 1.4f * dpi * down);
        float cornerRadius = (Kind == ButtonKind.Caption ? 7 : Kind == ButtonKind.Navigation ? 13 : 11) * dpi;
        var rect = new RectangleF(.5f+inset, .5f+inset, Width-1-2*inset, Height-1-2*inset);
        using var path = Astra.Round(rect, cornerRadius);
        using Brush brush = Kind == ButtonKind.Primary && Enabled
            ? new LinearGradientBrush(rect, Astra.Mix(fill, Color.White, .08), Astra.Mix(fill, Astra.AccentTint, .08), 90f)
            : new SolidBrush(fill);
        g.FillPath(brush, path);
        bool focusRing = Focused && ShowFocusCues;
        if (Kind == ButtonKind.Secondary || focusRing)
        {
            using var pen = new Pen(focusRing ? Astra.Accent : Astra.Mix(Astra.Border, Astra.Accent, .50*hot), Math.Max(1,dpi));
            g.DrawPath(pen, path);
        }
        if (Kind == ButtonKind.Navigation && active > 0)
        {
            using var rail = new Pen(Astra.Mix(fill,Astra.Accent,active), 3*dpi) { StartCap=LineCap.Round, EndCap=LineCap.Round };
            float half = Height * .19f * active;
            g.DrawLine(rail, 5*dpi, Height/2f-half, 5*dpi, Height/2f+half);
        }
        var bounds = ClientRectangle;
        bounds.Offset(0,(int)Math.Round(down*dpi));
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;
        if (Kind == ButtonKind.Caption)
        {
            using var pen = new Pen(ink, Math.Max(1, DeviceDpi / 96f));
            float cx = Width / 2f, cy = Height / 2f, radius = 4.5f * DeviceDpi / 96f;
            if (Text == "×") { g.DrawLine(pen, cx - radius, cy - radius, cx + radius, cy + radius); g.DrawLine(pen, cx + radius, cy - radius, cx - radius, cy + radius); }
            else if (Text == "—") g.DrawLine(pen, cx - radius, cy, cx + radius, cy);
            else g.DrawRectangle(pen, cx - radius, cy - radius, radius * 2, radius * 2);
            return;
        }
        if (Kind == ButtonKind.Navigation)
        {
            float scale = DeviceDpi / 96f;
            DrawNavigationIcon(g, ink, scale, fill);
            bounds = new Rectangle((int)((46 + hot*2) * scale), bounds.Y, Math.Max(1,Width - (int)(52 * scale)), Height);
            flags |= TextFormatFlags.Left;
        }
        else flags |= TextFormatFlags.HorizontalCenter;
        TextRenderer.DrawText(g, Text, Font, bounds, ink, flags);
    }

    private void DrawNavigationIcon(Graphics g, Color color, float scale, Color fill)
    {
        var saved = g.Save();
        try
        {
        g.TranslateTransform((17 + current.hover*2) * scale, Height / 2f - 8 * scale + current.press*scale);
        g.ScaleTransform(scale, scale);
        using var pen = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (Icon == NavigationIcon.Overview)
        {
            g.DrawRectangle(pen, 0, 0, 6, 6); g.DrawRectangle(pen, 10, 0, 6, 6);
            g.DrawRectangle(pen, 0, 10, 6, 6); g.DrawRectangle(pen, 10, 10, 6, 6);
        }
        else if (Icon == NavigationIcon.Settings)
        {
            g.DrawLine(pen, 0, 3, 16, 3); g.DrawLine(pen, 0, 12, 16, 12);
            using var brush = new SolidBrush(fill);
            g.FillEllipse(brush, 3, 0, 6, 6); g.DrawEllipse(pen, 3, 0, 6, 6);
            g.FillEllipse(brush, 9, 9, 6, 6); g.DrawEllipse(pen, 9, 9, 6, 6);
        }
        else if (Icon == NavigationIcon.Journal)
        {
            g.DrawRectangle(pen, 1, 0, 13, 16);
            g.DrawLine(pen, 5, 5, 10, 5); g.DrawLine(pen, 5, 9, 10, 9); g.DrawLine(pen, 5, 13, 8, 13);
        }
        else if (Icon == NavigationIcon.Applications)
        {
            g.DrawRectangle(pen, 0, 0, 16, 15); g.DrawLine(pen, 0, 5, 16, 5);
            g.DrawLine(pen, 5, 5, 5, 15); g.DrawLine(pen, 8, 9, 12, 9);
        }
        else if (Icon == NavigationIcon.Pets)
        {
            using var brush = new SolidBrush(color);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillEllipse(brush, 4f, 6.5f, 8f, 6.5f);
            g.FillEllipse(brush, 1.5f, 3.5f, 3f, 4f);
            g.FillEllipse(brush, 5.2f, 1f, 3.2f, 4.2f);
            g.FillEllipse(brush, 9.6f, 1f, 3.2f, 4.2f);
            g.FillEllipse(brush, 13.5f, 3.5f, 3f, 4f);
        }
        else if (Icon == NavigationIcon.Accounts)
        {
            g.DrawEllipse(pen, 5, 0, 6, 6);
            g.DrawArc(pen, 1, 8, 14, 14, 180, 180);
            g.DrawLine(pen, 1, 15, 1, 16); g.DrawLine(pen, 15, 15, 15, 16);
        }
        }
        finally { g.Restore(saved); }
    }
}

internal sealed class AstraActivityCard : AstraPanel
{
    private string message = "Проверяем состояние приложений…";
    private readonly ToolTip tooltip = new();
    private readonly AstraButton journal = new() { Text = "Журнал  →", Kind = ButtonKind.Quiet, Dock = DockStyle.Right, Width = 100, Margin = Padding.Empty };
    public event EventHandler? OpenJournal;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Message
    {
        get => message;
        set
        {
            message = value.ReplaceLineEndings(" ");
            AccessibleName = "Последнее действие: " + message;
            tooltip.SetToolTip(this, value);
            Invalidate();
        }
    }
    public AstraActivityCard()
    {
        Fill = Astra.Background;
        Padding = new Padding(18, 12, 12, 12);
        Radius = 12;
        Controls.Add(journal);
        journal.Click += (_, e) => OpenJournal?.Invoke(this, e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        float scale = DeviceDpi / 96f;
        int left = (int)(20 * scale), width = Math.Max(1, journal.Left - left - (int)(12 * scale));
        using var heading = new Font("Segoe UI", 8);
        using var body = new Font("Segoe UI", 10);
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;
        TextRenderer.DrawText(e.Graphics, "ПОСЛЕДНЕЕ ДЕЙСТВИЕ", heading,
            new Rectangle(left, (int)(12 * scale), width, (int)(20 * scale)), Astra.Muted, flags);
        TextRenderer.DrawText(e.Graphics, message, body,
            new Rectangle(left, (int)(33 * scale), width, (int)(27 * scale)), Astra.Muted, flags | TextFormatFlags.VerticalCenter);
    }
    protected override void Dispose(bool disposing) { if (disposing) tooltip.Dispose(); base.Dispose(disposing); }
}

internal sealed class AstraEmblem : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Busy
    {
        get => busy;
        set
        {
            busy = value;
            if (busy) animation.Start(); else animation.Stop();
            Invalidate();
        }
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Compact { get; set; }
    private int angle;
    private bool busy;
    private readonly System.Windows.Forms.Timer animation = new() { Interval = 45 };

    public AstraEmblem()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        animation.Tick += (_, _) => { if (Busy) { angle = (angle + 7) % 360; Invalidate(); } };
        AccessibleName = "Логотип Honestly TUN";
        AccessibleRole = AccessibleRole.Graphic;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float size = Math.Min(Width, Height), cx = Width / 2f, cy = Height / 2f;
        if (!Compact)
        {
            using var brush = new SolidBrush(Astra.AccentTint);
            g.FillEllipse(brush, cx - size * .46f, cy - size * .46f, size * .92f, size * .92f);
            using var border = new Pen(Color.FromArgb(70, 61, 99), 1);
            g.DrawEllipse(border, cx - size * .46f, cy - size * .46f, size * .92f, size * .92f);
            if (Busy)
            {
                using var spinner = new Pen(Astra.Accent, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawArc(spinner, cx - size * .46f, cy - size * .46f, size * .92f, size * .92f, angle, 85);
            }
        }
        float logoWidth = size * (Compact ? .98f : .75f);
        float logoHeight = logoWidth * HonestlyBrand.Logo.Height / HonestlyBrand.Logo.Width;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(HonestlyBrand.Logo, cx - logoWidth / 2, cy - logoHeight / 2, logoWidth, logoHeight);
    }

    protected override void Dispose(bool disposing) { if (disposing) animation.Dispose(); base.Dispose(disposing); }
}

internal sealed class AstraStatusCard : Control
{
    public Color Fill => Active ? Astra.ActiveSurface : Astra.Surface;
    public void AddPowerButton(AstraButton button)
    {
        Controls.Add(button);
        void Position()
        {
            float scale = DeviceDpi / 96f;
            button.SetBounds(Width - (int)(133 * scale), (int)(122 * scale), (int)(112 * scale), (int)(30 * scale));
        }
        Resize += (_, _) => Position(); Position();
    }
    public void AddOpenButton(AstraButton button)
    {
        Controls.Add(button);
        void Position()
        {
            float scale = DeviceDpi / 96f;
            button.SetBounds(Width - (int)(111 * scale), (int)(12 * scale), (int)(90 * scale), (int)(30 * scale));
        }
        Resize += (_, _) => Position();
        Position();
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string State { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Detail { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active { get; set; }

    public AstraStatusCard()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        AccessibleRole = AccessibleRole.StaticText;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = DeviceDpi / 96f;
        int pad = (int)(22 * scale);
        using var path = Astra.Round(new RectangleF(.5f, .5f, Width - 1, Height - 1), 14 * scale);
        using var fill = new SolidBrush(Fill);
        using var border = new Pen(Active ? Astra.Mix(Fill,Astra.Green,.38) : Astra.Border);
        g.FillPath(fill, path); g.DrawPath(border, path);
        using var halo = new SolidBrush(Color.FromArgb(Active ? 36 : 20, Active ? Astra.Green : Astra.Muted));
        g.FillEllipse(halo, pad-4*scale, 21*scale, 15*scale, 15*scale);
        using var dot = new SolidBrush(Active ? Astra.Green : Astra.Muted);
        g.FillEllipse(dot, pad, 25 * scale, 7 * scale, 7 * scale);
        using var heading = new Font("Segoe UI", 10, FontStyle.Regular);
        using var state = new Font("Segoe UI", 15, FontStyle.Bold);
        using var detail = new Font("Segoe UI", 9, FontStyle.Regular);
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;
        TextRenderer.DrawText(g, Title, heading, new Rectangle(pad + (int)(15 * scale), (int)(17 * scale), Math.Max(1, Width - pad - (int)(130 * scale)), (int)(25 * scale)), Astra.Muted, flags);
        TextRenderer.DrawText(g, State, state, new Rectangle(pad, (int)(46 * scale), Width - pad * 2, (int)(34 * scale)), Astra.Text, flags);
        TextRenderer.DrawText(g, Detail, detail, new Rectangle(pad, (int)(87 * scale), Width - pad * 2, (int)(24 * scale)), Astra.Muted, flags);
    }
}

internal sealed class AstraComboBox : ComboBox
{
    public AstraComboBox()
    {
        FlatStyle = FlatStyle.Flat;
        BackColor = Astra.Input;
        ForeColor = Astra.Text;
        Font = new Font("Segoe UI", 10);
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 26;
        MaxDropDownItems = 9;
        IntegralHeight = false;
        DropDownHeight = 240;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        using var fill = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Astra.AccentTint : Astra.Input);
        e.Graphics.FillRectangle(fill, e.Bounds);
        if (e.Index >= 0)
            TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font,
                Rectangle.Inflate(e.Bounds, -7, 0), Astra.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform);
    }
    protected override void WndProc(ref Message m)
    {
        int message = m.Msg;
        base.WndProc(ref m);
        if (message is not (0xF or 0x85 or 0x317 or 0x318) || !IsHandleCreated) return;
        bool print = message is 0x317 or 0x318;
        if (print && m.WParam == IntPtr.Zero) return;
        using var graphics = print ? Graphics.FromHdc(m.WParam) : Graphics.FromHwnd(Handle);
        using var background = new SolidBrush(Astra.Input);
        int edge = Math.Max(2, 2 * DeviceDpi / 96);
        int arrowWidth = Math.Max(24, 24 * DeviceDpi / 96);
        graphics.FillRectangle(background, 0, 0, Width, edge);
        graphics.FillRectangle(background, 0, Height - edge, Width, edge);
        graphics.FillRectangle(background, 0, 0, edge, Height);
        graphics.FillRectangle(background, Width - arrowWidth, 0, arrowWidth, Height);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var arrow = new Pen(Enabled ? Astra.Muted : Astra.Border, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = Width - arrowWidth / 2f, cy = Height / 2f;
        graphics.DrawLines(arrow, [new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2)]);
    }
}

internal sealed class AstraTitleBar : Panel
{
    private readonly Form owner;
    public AstraTitleBar(Form form)
    {
        owner = form;
        Dock = DockStyle.Top;
        Height = 42;
        BackColor = Astra.Background;
        var title = Astra.Label(form is MainForm ? "Honestly TUN" : form.Text, 9, Astra.Muted);
        title.AutoSize = false;
        title.Dock = DockStyle.Fill;
        title.TextAlign = ContentAlignment.MiddleLeft;
        title.Padding = new Padding(18, 0, 0, 0);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 132, WrapContents = false, BackColor = Astra.Background, Padding = new Padding(0, 4, 4, 4), Margin = Padding.Empty };
        foreach (var item in new[] { ("—", "Свернуть"), ("□", "Развернуть"), ("×", "Закрыть") })
        {
            var button = new AstraButton { Kind = ButtonKind.Caption, Text = item.Item1, AccessibleName = item.Item2, Size = new Size(40, 32), Margin = new Padding(1, 0, 1, 0), TabStop = false };
            button.Click += (_, _) =>
            {
                if (item.Item1 == "×") owner.Close();
                else if (item.Item1 == "—") owner.WindowState = FormWindowState.Minimized;
                else ToggleMaximize();
            };
            buttons.Controls.Add(button);
        }
        Controls.Add(title); Controls.Add(buttons);
        MouseDown += Drag; title.MouseDown += Drag;
        DoubleClick += (_, _) => ToggleMaximize(); title.DoubleClick += (_, _) => ToggleMaximize();
    }
    private void ToggleMaximize()
    {
        if (owner is MainForm main) main.ToggleWindowSize();
        else owner.WindowState = owner.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
    }
    private void Drag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(owner.Handle, 0xA1, 2, 0);
    }
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr handle, int message, nint wParam, nint lParam);
}
