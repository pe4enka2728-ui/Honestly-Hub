using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VpnZapretSwitch;

// Only a temporary painted cover is animated. Real pages keep their bounds,
// focus, scroll position and event handlers; rapid navigation cancels the cover.
internal static class AstraTransitions
{
    internal static void Change(Control host, Action change)
    {
        Stop(host);
        bool animate = host.IsHandleCreated && host.Visible && host.ClientSize.Width > 0 && host.ClientSize.Height > 0 &&
            (long)host.Width * host.Height <= 8_000_000 && AnimationsEnabled();
        Bitmap? before = animate ? Snapshot(host) : null;
        try { change(); host.PerformLayout(); }
        catch { before?.Dispose(); throw; }
        if (before is null) return;
        Bitmap? after = Snapshot(host);
        if (after is null) { before.Dispose(); return; }
        var cover = new Cover(host, before, after); host.Controls.Add(cover); cover.BringToFront(); cover.Start();
    }
    internal static void Stop(Control host, bool descendants = false)
    {
        foreach (Control child in host.Controls.Cast<Control>().ToArray())
            if (child is Cover) child.Dispose(); else if (descendants) Stop(child, true);
    }
    private static Bitmap? Snapshot(Control host)
    {
        Bitmap? bitmap = null;
        try { bitmap = new Bitmap(host.ClientSize.Width, host.ClientSize.Height); host.DrawToBitmap(bitmap, host.ClientRectangle); return bitmap; }
        catch { bitmap?.Dispose(); return null; }
    }
    internal static bool AnimationsEnabled() => SystemParametersInfo(0x1042, 0, out bool enabled, 0) && enabled;
    internal static double Ease(double progress) => 1 - Math.Pow(1 - Math.Clamp(progress, 0, 1), 3);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);
    private sealed class Cover : Control
    {
        private readonly Control host;
        private readonly Bitmap before, after;
        private readonly Stopwatch elapsed = new();
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
        internal Cover(Control host, Bitmap before, Bitmap after)
        {
            this.host = host; this.before = before; this.after = after;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            Bounds = host.ClientRectangle; TabStop = false; AccessibleRole = AccessibleRole.None;
            host.SizeChanged += HostSizeChanged;
            timer.Tick += (_, _) => { if (elapsed.ElapsedMilliseconds >= 220) Dispose(); else Invalidate(); };
        }
        internal void Start() { elapsed.Start(); timer.Start(); }
        private void HostSizeChanged(object? sender, EventArgs e) => Dispose();
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; } // HTTRANSPARENT
            base.WndProc(ref m);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            float remaining = (float)(1 - Ease(elapsed.Elapsed.TotalMilliseconds / 220));
            int offset = (int)Math.Round(remaining * 12 * DeviceDpi / 96f);
            if (offset > 0) e.Graphics.Clear(Astra.Backdrop(host));
            e.Graphics.DrawImageUnscaled(after, 0, offset);
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = remaining });
            e.Graphics.DrawImage(before, ClientRectangle, 0, 0, before.Width, before.Height, GraphicsUnit.Pixel, attributes);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); host.SizeChanged -= HostSizeChanged; before.Dispose(); after.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
