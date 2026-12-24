using System.Text.Json;

namespace VpnZapretSwitch;

internal sealed record AstraPalette(string Key, string Name, Color Background, Color Sidebar, Color Surface,
    Color ActiveSurface, Color Input, Color Border, Color Text, Color Muted, Color Accent, Color AccentTint)
{
    public override string ToString() => Name;
    internal Color[] Colors => [Background, Sidebar, Surface, ActiveSurface, Input, Border, Text, Muted, Accent, AccentTint];
}

internal static class AstraThemes
{
    internal static readonly AstraPalette[] All =
    [
        new("astra", "Astra · Лаванда", C(15,16,23), C(21,22,32), C(29,30,43), C(26,46,43), C(39,40,55), C(55,56,75), C(246,245,255), C(177,178,201), C(194,178,255), C(51,44,77)),
        new("ocean", "Ocean · Синий", C(13,20,29), C(17,26,37), C(23,34,47), C(23,48,45), C(29,43,59), C(44,62,80), C(235,244,252), C(153,178,197), C(130,202,246), C(26,57,78)),
        new("forest", "Forest · Зелёный", C(15,22,20), C(20,29,26), C(26,38,33), C(30,54,41), C(33,46,39), C(47,65,54), C(239,246,240), C(158,182,165), C(159,222,177), C(36,61,44)),
        new("rose", "Rose · Розовый", C(25,17,22), C(32,22,28), C(42,29,37), C(32,49,42), C(51,35,45), C(71,49,61), C(252,239,246), C(193,158,178), C(244,168,199), C(76,38,57)),
        new("graphite", "Graphite · Серый", C(18,19,20), C(24,25,27), C(31,33,35), C(32,48,42), C(39,41,44), C(56,59,63), C(244,245,246), C(169,173,179), C(207,217,230), C(49,56,65))
    ];
    internal static AstraPalette Current { get; private set; } = All[0];
    private static string StorePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HonestlyTUN", "appearance.json");
    private static Color C(int r, int g, int b) => Color.FromArgb(r,g,b);
    internal static void Load()
    {
        try
        {
            if (!File.Exists(StorePath)) return;
            var data = JsonSerializer.Deserialize<Appearance>(new FileInfo(StorePath).Length <= 4096 ? File.ReadAllBytes(StorePath) : Array.Empty<byte>());
            Current = Find(data?.Theme ?? "astra");
        }
        catch { Current = All[0]; }
    }
    internal static AstraPalette Find(string key) => All.FirstOrDefault(p => p.Key == key) ?? All[0];
    internal static void Apply(string key, bool save = true)
    {
        var next = Find(key);
        if (save)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
            string temp = StorePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(new Appearance(next.Key)));
                File.Move(temp, StorePath, true);
            }
            finally { File.Delete(temp); }
        }
        var previous = Current; Current = next;
        foreach (Form form in Application.OpenForms.Cast<Form>().ToArray())
        {
            AstraTransitions.Stop(form, descendants: true);
            Recolor(form, previous, next); form.Invalidate(true);
        }
    }
    internal static Color Map(Color color, AstraPalette previous, AstraPalette next)
    {
        if (color.A != 255) return color;
        var old = previous.Colors; var colors = next.Colors;
        for (int i = 0; i < old.Length; i++) if (color.ToArgb() == old[i].ToArgb()) return colors[i];
        return color;
    }
    internal static void Recolor(Control control, AstraPalette previous, AstraPalette next)
    {
        control.BackColor = Map(control.BackColor, previous, next);
        control.ForeColor = Map(control.ForeColor, previous, next);
        if (control is AstraPanel panel) { panel.Fill = Map(panel.Fill, previous, next); panel.Stroke = Map(panel.Stroke, previous, next); }
        foreach (Control child in control.Controls) Recolor(child, previous, next);
        control.Invalidate();
    }
    private sealed record Appearance(string Theme);
}
