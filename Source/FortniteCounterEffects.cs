using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VpnZapretSwitch;

internal sealed partial class FortniteCounterOverlay
{
    private sealed record Spark(float X, float Y, float Vx, float Vy, float Size, float Spin, int Shape, Color Color, double Created, double Life);
    private readonly List<Spark> sparks = [];
    private bool dragging;
    private Point dragCursor, dragOrigin;
    private ContextMenuStrip? placementMenu;
    internal bool PositionLocked { get; private set; } = true;
    internal event Action<Point>? PlacementChanged;
    internal event Action? LockRequested;
    internal event Action? CornerRequested;
    internal int ActiveParticleCount(double seconds) => sparks.Count(p => seconds >= p.Created && seconds - p.Created < p.Life);
    internal void SetPositionLocked(bool value)
    {
        PositionLocked = value; dragging = false; Capture = false;
        if (!IsHandleCreated) return;
        long styles = PetCounterNative.GetWindowLongPtr(Handle, -20).ToInt64();
        SetWindowLongPtr(Handle, -20, (nint)(value ? styles | 0x20 : styles & ~0x20));
        SetWindowPos(Handle, 0, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
    }
    private bool HandlePlacementMessage(ref Message message)
    {
        if (message.Msg == 0x84) { message.Result = PositionLocked ? -1 : 1; return true; }
        if (message.Msg == 0x21) { message.Result = 3; return true; }
        if (PositionLocked) return false;
        switch (message.Msg)
        {
            case 0x201:
                dragCursor = Cursor.Position; dragOrigin = Location; dragging = true; Capture = true; return true;
            case 0x200 when dragging:
                var next = new Point(dragOrigin.X + Cursor.Position.X - dragCursor.X, dragOrigin.Y + Cursor.Position.Y - dragCursor.Y);
                Location = KeepVisible(next, Size, Screen.AllScreens.Select(s => s.WorkingArea).ToArray()); return true;
            case 0x202 when dragging:
                dragging = false; Capture = false; PlacementChanged?.Invoke(Location); return true;
            case 0x203:
                dragging = false; Capture = false; PlacementChanged?.Invoke(Location); LockRequested?.Invoke(); return true;
            case 0x205:
                placementMenu ??= CreatePlacementMenu(); placementMenu.Show(Cursor.Position); return true;
            case 0x215:
                dragging = false; return false;
        }
        return false;
    }
    internal static Point KeepVisible(Point point, Size size, Rectangle[] screens)
    {
        if (screens.Length == 0) return point;
        Rectangle proposed = new(point, size);
        Rectangle chosen = screens.OrderByDescending(screen =>
        {
            Rectangle intersection = Rectangle.Intersect(screen, proposed);
            return (long)Math.Max(0, intersection.Width) * Math.Max(0, intersection.Height);
        }).First();
        return new Point(Math.Clamp(point.X, chosen.Left, Math.Max(chosen.Left, chosen.Right - size.Width)),
            Math.Clamp(point.Y, chosen.Top, Math.Max(chosen.Top, chosen.Bottom - size.Height)));
    }
    private ContextMenuStrip CreatePlacementMenu()
    {
        var menu = new ContextMenuStrip { BackColor = Astra.Surface, ForeColor = Astra.Text };
        menu.Items.Add("Зафиксировать", null, (_, _) => { PlacementChanged?.Invoke(Location); LockRequested?.Invoke(); });
        menu.Items.Add("Вернуть в выбранный угол", null, (_, _) => CornerRequested?.Invoke());
        return menu;
    }
    private void DrawBareReadout(Graphics graphics)
    {
        string text = count.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
        float middle = Width / 2f;
        using var number = new Font("Segoe UI", count >= 1000000 ? 25 : 34, FontStyle.Bold);
        DrawOutlined(graphics, text, number, new PointF(middle, 81), Color.FromArgb(255, 244, 251, 255));
        if (!PositionLocked)
        {
            using var hint = new Font("Segoe UI", 7.5f);
            DrawOutlined(graphics, "Перетащите · двойной щелчок фиксирует", hint, new PointF(middle, 140), Color.FromArgb(230, 210, 225, 243));
        }
    }
    private static void DrawOutlined(Graphics graphics, string text, Font font, PointF topCenter, Color color)
    {
        using var path = new GraphicsPath(); using var format = new StringFormat { Alignment = StringAlignment.Center };
        path.AddString(text, font.FontFamily, (int)font.Style, font.SizeInPoints * 96 / 72, topCenter, format);
        using var border = new Pen(Color.FromArgb(185, 7, 15, 29), 2.7f) { LineJoin = LineJoin.Round };
        graphics.DrawPath(border, path); using var fill = new SolidBrush(color); graphics.FillPath(fill, path);
    }
    private void AddParticleBurst(double seconds)
    {
        sparks.RemoveAll(spark => seconds - spark.Created >= spark.Life);
        if (sparks.Count > 224) sparks.RemoveRange(0, sparks.Count - 224);
        Color[] colors = [Color.FromArgb(255, 230, 138), Color.FromArgb(107, 235, 248), Color.FromArgb(255, 149, 183), Color.White];
        var random = Random.Shared;
        for (int i = 0; i < 32; i++)
        {
            float angle = (float)(i * Math.PI * 2 / 32 + (random.NextDouble() - .5) * .12);
            float speed = (float)(45 + random.NextDouble() * 65);
            float ring = 27 + (float)random.NextDouble() * 18;
            sparks.Add(new Spark(Width / 2f + MathF.Cos(angle) * ring, 99 + MathF.Sin(angle) * ring,
                MathF.Cos(angle) * speed, MathF.Sin(angle) * speed - 38,
                1.4f + (float)random.NextDouble() * 2, (float)random.NextDouble() * 360, i % 3, colors[i % colors.Length], seconds, .65 + random.NextDouble() * .6));
        }
    }
    private void DrawParticles(Graphics graphics, double seconds)
    {
        sparks.RemoveAll(spark => seconds - spark.Created >= spark.Life);
        foreach (var spark in sparks)
        {
            double age = seconds - spark.Created; if (age < 0) continue;
            float time = (float)age, progress = time / (float)spark.Life;
            float x = spark.X + spark.Vx * time, y = spark.Y + spark.Vy * time + 80 * time * time;
            int alpha = (int)(255 * Math.Pow(1 - progress, .75));
            float radius = spark.Size * (1 - progress * .4f);
            var transform = graphics.Save(); graphics.TranslateTransform(x, y); graphics.RotateTransform(spark.Spin + time * 140);
            using var fill = new SolidBrush(Color.FromArgb(alpha, spark.Color));
            using var glow = new SolidBrush(Color.FromArgb(alpha / 12, spark.Color)); graphics.FillEllipse(glow, -radius * 2, -radius * 2, radius * 4, radius * 4);
            if (spark.Shape == 0)
                graphics.FillPolygon(fill, new PointF[] { new(0, -radius * 1.5f), new(radius * .3f, -radius * .3f), new(radius * 1.5f, 0), new(radius * .3f, radius * .3f), new(0, radius * 1.5f), new(-radius * .3f, radius * .3f), new(-radius * 1.5f, 0), new(-radius * .3f, -radius * .3f) });
            else if (spark.Shape == 1) graphics.FillRectangle(fill, -radius / 2, -radius * 1.6f, radius, radius * 3.2f);
            else graphics.FillEllipse(fill, -radius / 2, -radius / 2, radius, radius);
            graphics.Restore(transform);
        }
    }
    private void DisposePlacement() { placementMenu?.Dispose(); sparks.Clear(); }
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] private static extern nint SetWindowLongPtr(nint window, int index, nint value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
