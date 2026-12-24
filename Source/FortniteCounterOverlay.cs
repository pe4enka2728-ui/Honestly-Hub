using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace VpnZapretSwitch;

internal sealed partial class FortniteCounterOverlay : Form
{
    private readonly Bitmap[] poses;
    private readonly Rectangle[] poseBounds;
    private readonly float maximumAspect;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer animation = new() { Interval = 33 };
    private int count, oldCount, petSize = 240;
    private double changedAt = -10;
    private bool increment;
    internal bool LastPresentationSucceeded { get; private set; }
    internal int LastPresentationError { get; private set; }
    internal double AnimationTime => clock.Elapsed.TotalSeconds;
    internal FortniteCounterOverlay(string[] paths)
    {
        poses = new Bitmap[3];
        poseBounds = new Rectangle[3];
        try
        {
            for (int i = 0; i < poses.Length; i++)
            {
                if (new FileInfo(paths[i]).Length > 25000000) throw new InvalidDataException("Изображение питомца слишком большое.");
                using var stream = File.OpenRead(paths[i]); using var source = Image.FromStream(stream);
                if (source.Width > 4096 || source.Height > 4096) throw new InvalidDataException("Слишком большой кадр питомца.");
                poses[i] = new Bitmap(source);
            }
            for (int i = 0; i < poses.Length; i++) poseBounds[i] = AlphaBounds(poses[i]);
            maximumAspect = poseBounds.Max(bounds => bounds.Width / (float)bounds.Height);
        }
        catch { foreach (var pose in poses) pose?.Dispose(); throw; }
        Text = "Сундуки · Honestly TUN";
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual;
        animation.Tick += (_, _) => Present();
        VisibleChanged += (_, _) => { animation.Enabled = Visible; if (Visible) Present(); };
        SetPetSize(petSize);
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var value = base.CreateParams; value.ExStyle |= 0x80000 | 0x80 | 0x08000000; if (PositionLocked) value.ExStyle |= 0x20; return value; }
    }
    protected override void WndProc(ref Message m)
    {
        if (HandlePlacementMessage(ref m)) return;
        base.WndProc(ref m);
    }
    internal void SetPetSize(int size)
    {
        petSize = Math.Clamp(size, 120, 480);
        int width = Math.Max(360, (int)Math.Ceiling(petSize * maximumAspect) + 48);
        ClientSize = new Size(width, petSize + 170);
        if (Visible) Present();
    }
    internal void SetCount(int value, bool animate)
    {
        oldCount = count; count = value; increment = animate;
        changedAt = animate ? clock.Elapsed.TotalSeconds : -10;
        if (animate) AddParticleBurst(changedAt);
        if (Visible) Present();
    }
    internal Bitmap Render(double seconds)
    {
        var frame = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(frame);
        g.Clear(Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        double age = seconds - changedAt;
        DrawBareReadout(g);
        DrawParticles(g, seconds);
        int poseIndex = age is >= 0 and < 0.42 ? 1 : seconds % 4.7 > 4.52 ? 2 : 0;
        var sourceBounds = poseBounds[poseIndex];
        float breath = (float)(Math.Sin(seconds * 2.1) * 1.1);
        float height = petSize + breath;
        float width = height * sourceBounds.Width / sourceBounds.Height;
        g.DrawImage(poses[poseIndex], new RectangleF((Width - width) / 2, Height - height - 7, width, height), sourceBounds, GraphicsUnit.Pixel);
        return frame;
    }
    private static void DrawNumber(Graphics g, int value, Font font, float x, float y, float opacity)
    {
        using var brush = new SolidBrush(Color.FromArgb((int)(Math.Clamp(opacity, 0, 1) * 255), 242, 249, 255));
        g.DrawString(value.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")), font, brush, x, y);
    }
    private static void DrawChest(Graphics g, RectangleF bounds)
    {
        using var body = new SolidBrush(Color.FromArgb(255, 163, 101, 40));
        using var lid = new SolidBrush(Color.FromArgb(255, 242, 191, 89));
        using var border = new Pen(Color.FromArgb(255, 255, 218, 133), 2);
        using var outline = Astra.Round(bounds, 5); g.FillPath(body, outline); g.DrawPath(border, outline);
        g.FillRectangle(lid, bounds.X + 2, bounds.Y + 6, bounds.Width - 4, 5);
        g.DrawLine(border, bounds.X + 7, bounds.Y + 2, bounds.X + 7, bounds.Bottom - 1);
        g.DrawLine(border, bounds.Right - 7, bounds.Y + 2, bounds.Right - 7, bounds.Bottom - 1);
        g.FillRectangle(lid, bounds.X + bounds.Width / 2 - 3, bounds.Y + 11, 6, 8);
    }
    private void Present()
    {
        if (!Visible || IsDisposed || !IsHandleCreated) return;
        using var frame = Render(clock.Elapsed.TotalSeconds);
        nint screen = GetDC(0), memory = 0, bitmap = 0, previous = 0;
        try
        {
            memory = CreateCompatibleDC(screen); bitmap = frame.GetHbitmap(Color.FromArgb(0)); previous = SelectObject(memory, bitmap);
            var target = new NativePoint(Left, Top); var origin = new NativePoint(0, 0); var size = new NativeSize(Width, Height);
            var blend = new Blend { Alpha = 255, Format = 1 };
            LastPresentationSucceeded = UpdateLayeredWindow(Handle, screen, ref target, ref size, memory, ref origin, 0, ref blend, 2);
            LastPresentationError = LastPresentationSucceeded ? 0 : Marshal.GetLastWin32Error();
        }
        finally
        {
            if (previous != 0) SelectObject(memory, previous);
            if (bitmap != 0) DeleteObject(bitmap);
            if (memory != 0) DeleteDC(memory);
            if (screen != 0) ReleaseDC(0, screen);
        }
    }
    private static Rectangle AlphaBounds(Bitmap bitmap)
    {
        var area = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int left = bitmap.Width, top = bitmap.Height, right = -1, bottom = -1;
            byte[] row = new byte[Math.Abs(data.Stride)];
            for (int y = 0; y < bitmap.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                for (int x = 0; x < bitmap.Width; x++) if (row[x * 4 + 3] >= 32)
                { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
            }
            if (right < left || bottom < top) throw new InvalidDataException("Пустое изображение питомца.");
            return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }
        finally { bitmap.UnlockBits(data); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { animation.Dispose(); DisposePlacement(); foreach (var pose in poses) pose.Dispose(); }
        base.Dispose(disposing);
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint(int x, int y) { public int X = x, Y = y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeSize(int width, int height) { public int Width = width, Height = height; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Blend { public byte Operation, Flags, Alpha, Format; }
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint bitmap);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint value);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(nint window, nint destination, ref NativePoint position, ref NativeSize size, nint source, ref NativePoint origin, uint key, ref Blend blend, uint flags);
}
