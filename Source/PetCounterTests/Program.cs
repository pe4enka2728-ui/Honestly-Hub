using System.Drawing;
using System.IO;
using System.Text.Json;
using VpnZapretSwitch;

internal static class Program
{
    private static int checks;
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
    private static void Throws(Action action, string name) { try { action(); } catch { checks++; return; } throw new Exception(name); }
    [STAThread] private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        string root = Path.Combine(AppContext.BaseDirectory, "counter-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Binding(); Edge(); Persistence(root); Counter(root); Ui(root);
        if (args.Length == 3) Overlay(root, args);
        Console.WriteLine($"PASS: {checks} Fortnite pet counter checks. No Fortnite launch, real input simulation or existing pet window changes.");
    }
    private static void Binding()
    {
        var held = new HashSet<int>(); bool Down(int key) => held.Contains(key);
        var mouse = new PetCounterBinding(5); Check(mouse.Display.Contains("Mouse 4"), "Side mouse button name");
        held.Add(5); Check(mouse.Matches(Down), "Side button detected"); held.Add(16); Check(mouse.Matches(Down), "Unmodified bind still works while sprinting");
        var chord = new PetCounterBinding(0x4b, Ctrl: true); held.Clear(); held.Add(0x4b);
        Check(!chord.Matches(Down), "Required modifier enforced"); held.Add(17); Check(chord.Matches(Down), "Ctrl + K");
        Check(new PetCounterBinding(6).Display.Contains("Mouse 5"), "Second side mouse button name");
        Check(new PetCounterBinding(0x70).Display == "F1", "Function key name");
        Check(new PetCounterBinding(27).Display == "Escape", "Escape can be assigned");
        Check(PetCounterBinding.IsModifier(160) && !PetCounterBinding.IsModifier(5), "Capture distinguishes keys and modifiers");
    }
    private static void Edge()
    {
        var input = new PetCounterPressEdge();
        Check(!input.Poll(true, true, true), "Key held on activation does not count");
        Check(!input.Poll(true, false, false), "Release arms input");
        Check(input.Poll(true, true, true), "Fresh press counts");
        Check(!input.Poll(true, true, true), "Holding does not repeat");
        Check(!input.Poll(true, false, false) && input.Poll(true, true, true), "Release then second click");
        Check(!input.Poll(false, true, true), "Background is gated");
        Check(!input.Poll(true, true, true), "Returning while held does not count");
        input.Poll(true, false, false); Check(!input.Poll(true, true, false), "Wrong chord does not count");
        input.Poll(true, false, false); Check(input.Poll(true, true, true), "Correct chord after release counts");
        input.Reset(); Check(!input.Poll(true, true, true), "New binding re-arms without phantom press");
    }
    private static void Persistence(string root)
    {
        string file = Path.Combine(root, "settings.json"); var store = new PetCounterStore(file);
        var value = store.Load(); Check(value.Binding.Key == 5 && value.Count == 0, "Default configuration");
        value.Count = 73; value.Binding = new(6, Shift: true); store.Save(value);
        var read = store.Load(); Check(read.Count == 73 && read.Binding.Shift && read.Binding.Key == 6, "Count and chord survive restart");
        value.PositionX = -1200; value.PositionY = 140; value.PositionLocked = false; store.Save(value);
        read = store.Load(); Check(read.PositionX == -1200 && read.PositionY == 140 && !read.PositionLocked, "Custom position and edit mode survive restart");
        value.PositionX = null; value.PositionY = null; value.PositionLocked = true; store.Save(value);
        string before = File.ReadAllText(file); value.Count = -1; Throws(() => store.Save(value), "Negative count rejected");
        Check(File.ReadAllText(file) == before, "Invalid write preserves file");
        value.Count = 74; value.PetSize = 119; Throws(() => store.Save(value), "Bad size rejected"); value.PetSize = 240;
        value.Binding = new(255); Throws(() => store.Save(value), "Bad virtual key rejected"); value.Binding = new(5);
        store.Save(value); Check(File.ReadAllText(file + ".backup") == before, "Atomic write keeps previous value");
        File.WriteAllText(file, "{\"Count\":12,\"Future\":{\"Value\":42}}");
        value = store.Load(); store.Save(value); using var doc = JsonDocument.Parse(File.ReadAllText(file));
        Check(doc.RootElement.GetProperty("Future").GetProperty("Value").GetInt32() == 42, "Future configuration keys preserved");
        File.WriteAllText(file, "broken"); Throws(() => store.Load(), "Corrupt settings detected");
        Check(!Directory.EnumerateFiles(root, "*.tmp").Any(), "No incomplete writes remain");
    }
    private static void Counter(string root)
    {
        var store = new PetCounterStore(Path.Combine(root, "count.json"));
        using (var counter = new FortnitePetCounter(store))
        {
            counter.Adjust(1); counter.Adjust(1); counter.Flush(); Check(counter.Configuration.Count == 2, "Manual increment");
            counter.Adjust(-5); Check(counter.Configuration.Count == 0, "No negative counts");
            counter.Adjust(int.MaxValue); Check(counter.Configuration.Count == 999999999, "Overflow clamped");
            counter.Reset(); Check(store.Load().Count == 0, "Reset persisted");
            counter.Adjust(7); counter.Apply(true, false, new(6), 260, 2);
            Check(counter.Configuration.Count == 7 && store.Load().Binding.Key == 6, "Settings save keeps count");
            Throws(() => counter.Apply(true, true, new(0), 240, 0), "Invalid settings change rejected");
            Check(counter.Configuration.Binding.Key == 6 && counter.Configuration.Count == 7, "Failed apply keeps current configuration");
        }
        using var reopened = new FortnitePetCounter(store); Check(reopened.Configuration.Count == 7, "Flush on disposal");
        Check(FortnitePetCounter.IsFortniteName("FortniteClient-Win64-Shipping") && FortnitePetCounter.IsFortniteName("FortniteClient-Win64-Shipping_EAC_EOS"), "Fortnite client names");
        Check(!FortnitePetCounter.IsFortniteName("EpicGamesLauncher") && !FortnitePetCounter.IsFortniteName("FortniteInstaller"), "Launcher is not a game session");
    }
    private static void Ui(string root)
    {
        using var host = new Form { ClientSize = new Size(710, 330), BackColor = Color.FromArgb(16, 17, 23) };
        using var card = new FortniteCounterSettingsCard { Dock = DockStyle.Fill };
        host.Controls.Add(card); host.Show(); Application.DoEvents();
        Check(card.Controls.Find("SaveFortniteCounter", true).Length == 1, "Counter settings visible");
        Check(card.Controls.Find("MoveFortniteCounter", true).Length == 1, "Move and lock controls visible");
        foreach (Control control in Flatten(card)) if (control is Button or NumericUpDown or ComboBox)
            Check(control.Right <= control.Parent!.ClientSize.Width + 1 && control.Bottom <= control.Parent.ClientSize.Height + 1, "Control fits: " + control.Text);
        using var bitmap = new Bitmap(host.Width, host.Height); host.DrawToBitmap(bitmap, new Rectangle(Point.Empty, host.Size));
        bitmap.Save(Path.Combine(root, "settings.png")); host.Close();
    }
    private static IEnumerable<Control> Flatten(Control root)
    { foreach (Control child in root.Controls) { yield return child; foreach (var nested in Flatten(child)) yield return nested; } }
    private static void Overlay(string root, string[] paths)
    {
        using var overlay = new FortniteCounterOverlay(paths); overlay.SetCount(12, false);
        using (var frame = overlay.Render(3))
        {
            frame.Save(Path.Combine(root, "counter.png")); Check(frame.GetPixel(0, 0).A == 0, "True per-pixel transparent overlay");
            Check(frame.GetPixel(frame.Width / 2 - 95, 80).A == 0, "Counter has no plaque background");
        }
        overlay.SetCount(13, true); double at = overlay.AnimationTime + .12;
        Check(overlay.ActiveParticleCount(at) == 32, "Increment emits particle burst");
        using (var frame = overlay.Render(at)) frame.Save(Path.Combine(root, "counter-increment.png"));
        string particleFrames = Path.Combine(root, "particle-frames"); Directory.CreateDirectory(particleFrames);
        for (int i = 0; i < 36; i++)
            using (var frame = overlay.Render(at - .12 + i / 30.0)) frame.Save(Path.Combine(particleFrames, $"frame_{i:00000}.png"));
        Check(overlay.ActiveParticleCount(at + 2) == 0, "Particles expire");
        overlay.SetCount(999999999, false); using (var frame = overlay.Render(3)) frame.Save(Path.Combine(root, "counter-large.png"));
        for (int i = 0; i < 100; i++) using (var frame = overlay.Render(i / 30.0)) { if (frame.Width != overlay.Width) throw new Exception("Render frame lifecycle"); }
        Check(true, "100 animation frames rendered and disposed");
        overlay.Show(); Application.DoEvents();
        Check(overlay.LastPresentationSucceeded, "Native layered window presented: " + overlay.LastPresentationError);
        long styles = PetCounterNative.GetWindowLongPtr(overlay.Handle, -20).ToInt64();
        Check((styles & 0x08000020) == 0x08000020, "Click-through overlay cannot take focus"); overlay.Hide();
        overlay.SetPositionLocked(false); styles = PetCounterNative.GetWindowLongPtr(overlay.Handle, -20).ToInt64();
        Check((styles & 0x20) == 0 && (styles & 0x08000000) != 0, "Editable overlay accepts dragging without activation");
        overlay.SetPositionLocked(true); styles = PetCounterNative.GetWindowLongPtr(overlay.Handle, -20).ToInt64();
        Check((styles & 0x20) != 0, "Pin restores click-through");
        var screens = new[] { new Rectangle(-1920, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1080) };
        Check(FortniteCounterOverlay.KeepVisible(new Point(-1500, 40), new Size(360, 410), screens).X == -1500, "Negative monitor coordinates retained");
        Check(FortniteCounterOverlay.KeepVisible(new Point(1800, 1000), new Size(360, 410), screens) == new Point(1560, 670), "Offscreen position clamped");
        Check(!overlay.ShowInTaskbar, "Overlay absent from taskbar");
        Console.WriteLine("Overlay previews: " + root);
    }
}
