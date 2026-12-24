using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VpnZapretSwitch;

public sealed record PetCounterBinding(int Key = 5, bool Ctrl = false, bool Shift = false, bool Alt = false, bool Win = false)
{
    public string Display => string.Join(" + ", new[] { Ctrl ? "Ctrl" : "", Shift ? "Shift" : "", Alt ? "Alt" : "", Win ? "Win" : "", KeyName(Key) }.Where(s => s.Length > 0));
    public static bool IsModifier(int key) => key is 16 or 17 or 18 or 91 or 92 or >= 160 and <= 165;
    public static string KeyName(int key) => key switch
    {
        1 => "ЛКМ", 2 => "ПКМ", 4 => "Средняя кнопка мыши", 5 => "Mouse 4 · боковая", 6 => "Mouse 5 · боковая",
        16 => "Shift", 17 => "Ctrl", 18 => "Alt", 91 => "Win слева", 92 => "Win справа",
        _ => Enum.IsDefined(typeof(Keys), key) ? ((Keys)key).ToString() : $"Клавиша {key}"
    };
    public bool Matches(Func<int, bool> down) => down(Key) && (!Ctrl || down(17)) && (!Shift || down(16)) && (!Alt || down(18)) && (!Win || down(91) || down(92));
}

public sealed class PetCounterConfiguration
{
    public bool Enabled { get; set; } = true;
    public bool OnlyInFortnite { get; set; } = true;
    public PetCounterBinding Binding { get; set; } = new();
    public int Count { get; set; }
    public int PetSize { get; set; } = 240;
    public int Corner { get; set; }
    public bool PositionLocked { get; set; } = true;
    public int? PositionX { get; set; }
    public int? PositionY { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
    public void Validate()
    {
        if (Binding is null || Binding.Key is < 1 or > 254) throw new InvalidDataException("Некорректная кнопка счётчика.");
        if (Count is < 0 or > 999999999 || PetSize is < 120 or > 480 || Corner is < 0 or > 3) throw new InvalidDataException("Некорректные настройки счётчика.");
        if (PositionX.HasValue != PositionY.HasValue || PositionX is < -1000000 or > 1000000 || PositionY is < -1000000 or > 1000000)
            throw new InvalidDataException("Некорректная позиция счётчика.");
    }
}

public sealed class PetCounterStore(string path)
{
    public PetCounterConfiguration Load()
    {
        if (!File.Exists(path)) return new();
        if (new FileInfo(path).Length > 65536) throw new InvalidDataException("Файл счётчика слишком большой.");
        var result = JsonSerializer.Deserialize<PetCounterConfiguration>(File.ReadAllText(path)) ?? throw new InvalidDataException("Пустой файл счётчика.");
        result.Validate(); return result;
    }
    public void Save(PetCounterConfiguration value)
    {
        value.Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { JsonSerializer.Serialize(stream, value, new JsonSerializerOptions { WriteIndented = true }); stream.Flush(true); }
            if (File.Exists(path)) File.Replace(temporary, path, path + ".backup", true);
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}

public sealed class PetCounterPressEdge
{
    private bool previous;
    private bool ready;
    public bool Poll(bool active, bool baseDown, bool chordMatches)
    {
        if (!active) { previous = baseDown; ready = false; return false; }
        if (!ready) { previous = baseDown; if (!baseDown) ready = true; return false; }
        bool pressed = baseDown && !previous && chordMatches;
        previous = baseDown; return pressed;
    }
    public void Reset() { previous = false; ready = false; }
}

public sealed class FortnitePetCounter : IDisposable
{
    public static FortnitePetCounter Shared { get; } = new(new PetCounterStore(Path.Combine(AppContext.BaseDirectory, "pet-fortnite.json")));
    private readonly PetCounterStore store;
    private readonly System.Windows.Forms.Timer processTimer = new() { Interval = 2000 };
    private readonly System.Windows.Forms.Timer inputTimer = new() { Interval = 8 };
    private readonly PetCounterPressEdge edge = new();
    private readonly Dictionary<nint, (uint Pid, long Started)> hiddenPets = [];
    private HashSet<uint> gamePids = [];
    private FortniteCounterOverlay? overlay;
    private bool started, scanning, dirty, disposed, capturing;
    private long lastSave, previewUntil;
    private string character = "";
    public PetCounterConfiguration Configuration { get; private set; }
    public string Status { get; private set; } = "Ожидаем Fortnite.";
    public bool GameRunning => gamePids.Count > 0;
    public bool IsCapturing { get => capturing; set { capturing = value; edge.Reset(); } }
    public event EventHandler? Changed;
    public FortnitePetCounter(PetCounterStore store)
    {
        this.store = store;
        try { Configuration = store.Load(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        { Configuration = new() { Enabled = false }; Status = "Не удалось прочитать настройки счётчика. Сохраните их заново."; }
        processTimer.Tick += async (_, _) => await RefreshGameAsync();
        inputTimer.Tick += (_, _) => PollInput();
    }
    public void Start()
    {
        if (started || disposed) return;
        started = true; processTimer.Start(); _ = RefreshGameAsync();
    }
    public void Apply(bool enabled, bool onlyInGame, PetCounterBinding binding, int size, int corner)
    {
        var previous = Configuration;
        var value = new PetCounterConfiguration { Enabled = enabled, OnlyInFortnite = onlyInGame, Binding = binding, Count = previous.Count, PetSize = size, Corner = corner,
            PositionLocked = previous.PositionLocked, PositionX = corner == previous.Corner ? previous.PositionX : null, PositionY = corner == previous.Corner ? previous.PositionY : null, Extra = previous.Extra };
        store.Save(value); Configuration = value; dirty = false; edge.Reset();
        overlay?.SetPetSize(size); UpdateMode(); Changed?.Invoke(this, EventArgs.Empty);
    }
    public void Adjust(int amount)
    {
        int count = (int)Math.Clamp((long)Configuration.Count + amount, 0, 999999999);
        if (count == Configuration.Count) return;
        Configuration.Count = count; dirty = true; overlay?.SetCount(count, amount > 0);
        Changed?.Invoke(this, EventArgs.Empty);
    }
    public void Reset() { Configuration.Count = 0; dirty = true; overlay?.SetCount(0, false); Flush(); Changed?.Invoke(this, EventArgs.Empty); }
    public void Preview() { previewUntil = Environment.TickCount64 + 10000; UpdateMode(); }
    public void SetPositionLocked(bool value)
    {
        Configuration.PositionLocked = value;
        if (value && overlay is not null) { Configuration.PositionX = overlay.Left; Configuration.PositionY = overlay.Top; }
        dirty = true; Flush(); edge.Reset();
        previewUntil = value ? Environment.TickCount64 + 10000 : long.MaxValue;
        overlay?.SetPositionLocked(value); UpdateMode();
    }
    public void ResetPosition()
    {
        Configuration.PositionX = null; Configuration.PositionY = null; Configuration.PositionLocked = true;
        dirty = true; Flush(); edge.Reset(); previewUntil = Environment.TickCount64 + 10000;
        overlay?.SetPositionLocked(true); UpdateMode();
    }
    private void StorePlacement(Point point)
    {
        Configuration.PositionX = point.X; Configuration.PositionY = point.Y; dirty = true; Flush();
        Changed?.Invoke(this, EventArgs.Empty);
    }
    public void Flush()
    {
        if (!dirty) return;
        lastSave = Environment.TickCount64;
        try { store.Save(Configuration); dirty = false; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Status = "Счётчик работает, но число не сохранено: " + ex.Message; }
    }
    private async Task RefreshGameAsync()
    {
        if (scanning || disposed) return;
        scanning = true;
        try
        {
            var observed = await Task.Run(() =>
            {
                var ids = new HashSet<uint>();
                if (!Configuration.Enabled) return ids;
                using var current = Process.GetCurrentProcess();
                foreach (var process in Process.GetProcesses())
                using (process)
                    try { if (IsFortniteName(process.ProcessName) && process.SessionId == current.SessionId) ids.Add((uint)process.Id); }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                return ids;
            });
            if (disposed) return;
            gamePids = observed; UpdateMode(); Flush();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        { Status = "Не удалось проверить Fortnite: " + ex.Message; }
        finally { scanning = false; }
    }
    public static bool IsFortniteName(string name) => name.StartsWith("FortniteClient-Win64-Shipping", StringComparison.OrdinalIgnoreCase);
    private void UpdateMode()
    {
        if (disposed) return;
        bool preview = Environment.TickCount64 < previewUntil;
        bool active = preview || !Configuration.PositionLocked || Configuration.Enabled && GameRunning;
        if (!active)
        {
            inputTimer.Stop(); edge.Reset(); overlay?.Hide(); RestorePets(); Flush();
            Status = Configuration.Enabled ? "Ожидаем Fortnite." : "Режим Fortnite выключен.";
            Changed?.Invoke(this, EventArgs.Empty); return;
        }
        try
        {
            string selected = ThatPetService.GetActiveCharacter();
            if (overlay is null || character != selected)
            {
                overlay?.Dispose();
                overlay = new FortniteCounterOverlay(LoadCountingPoses(selected));
                overlay.PlacementChanged += StorePlacement;
                overlay.LockRequested += () => SetPositionLocked(true);
                overlay.CornerRequested += ResetPosition;
                overlay.SetPositionLocked(Configuration.PositionLocked);
                character = selected; overlay.SetPetSize(Configuration.PetSize); overlay.SetCount(Configuration.Count, false);
            }
            PositionOverlay();
            if (!overlay.Visible) overlay.Show();
            if (!overlay.LastPresentationSucceeded) throw new System.ComponentModel.Win32Exception(overlay.LastPresentationError, "Windows не показала прозрачное окно счётчика.");
            if (Configuration.Enabled && GameRunning) HidePets();
            inputTimer.Start();
            Status = !Configuration.PositionLocked ? "Перетащите питомца или число. Двойной щелчок или «Зафиксировать» сохраняет позицию."
                : preview && !GameRunning ? "Предпросмотр на 10 секунд." : "Fortnite запущен · +1: " + Configuration.Binding.Display;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { inputTimer.Stop(); overlay?.Hide(); RestorePets(); Status = "Не удалось показать питомца: " + ex.Message; }
        Changed?.Invoke(this, EventArgs.Empty);
    }
    private void PollInput()
    {
        bool preview = Environment.TickCount64 < previewUntil;
        if (!GameRunning && !preview && Configuration.PositionLocked) { UpdateMode(); return; }
        uint foreground = 0; PetCounterNative.GetWindowThreadProcessId(PetCounterNative.GetForegroundWindow(), out foreground);
        var binding = Configuration.Binding;
        bool down = PetCounterNative.Down(binding.Key);
        bool active = Configuration.Enabled && GameRunning && !capturing && Configuration.PositionLocked && (!Configuration.OnlyInFortnite || gamePids.Contains(foreground));
        if (edge.Poll(active, down, binding.Matches(PetCounterNative.Down))) Adjust(1);
        if (dirty && Environment.TickCount64 - lastSave > 1000) Flush();
    }
    private void PositionOverlay()
    {
        if (overlay is null) return;
        if (!Configuration.PositionLocked && overlay.Capture) return;
        if (Configuration.PositionX is int customX && Configuration.PositionY is int customY)
        {
            overlay.Location = FortniteCounterOverlay.KeepVisible(new Point(customX, customY), overlay.Size, Screen.AllScreens.Select(s => s.WorkingArea).ToArray());
            return;
        }
        var foreground = PetCounterNative.GetForegroundWindow();
        PetCounterNative.GetWindowThreadProcessId(foreground, out uint pid);
        var screen = gamePids.Contains(pid) ? Screen.FromHandle(foreground) : Screen.PrimaryScreen;
        Rectangle area = screen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        int pad = 24;
        int x = Configuration.Corner is 1 or 3 ? area.Left + pad : area.Right - overlay.Width - pad;
        int y = Configuration.Corner >= 2 ? area.Top + pad : area.Bottom - overlay.Height - pad;
        overlay.Location = new Point(Math.Max(area.Left, x), Math.Max(area.Top, y));
    }
    private static string[] LoadCountingPoses(string selected)
    {
        string[]? fallback = null;
        foreach (var directory in Directory.EnumerateDirectories(ThatPetService.PacksFolder))
        {
            string manifest = Path.Combine(directory, "pack.json");
            if (!File.Exists(manifest)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
            string id = doc.RootElement.GetProperty("id").GetString() ?? "";
            if (!doc.RootElement.TryGetProperty("poses", out var poses)) continue;
            string Resolve(params string[] names)
            {
                foreach (string name in names)
                    if (poses.TryGetProperty(name, out var entry) && entry.TryGetProperty("file", out var file))
                    {
                        string path = Path.GetFullPath(Path.Combine(directory, file.GetString() ?? ""));
                        if (path.StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(path)) return path;
                    }
                return "";
            }
            string idle = Resolve("chest_count_idle", "sit_floor", "sleep_sit");
            if (idle.Length == 0) continue;
            string tap = Resolve("chest_count_tap"), blink = Resolve("chest_count_blink");
            var result = new[] { idle, tap.Length > 0 ? tap : idle, blink.Length > 0 ? blink : idle };
            if (id.Equals(selected, StringComparison.OrdinalIgnoreCase) || ThatPetService.NormalizeCharacterId(id).Equals(selected, StringComparison.OrdinalIgnoreCase)) return result;
            if (id.Equals("mesmerizer-miku", StringComparison.OrdinalIgnoreCase)) fallback = result;
        }
        return fallback ?? throw new FileNotFoundException("У выбранной модели нет сидячей позы.");
    }
    private void HidePets()
    {
        var processes = new Dictionary<uint, long>();
        foreach (var process in Process.GetProcessesByName("thatpet"))
        using (process)
            try
            {
                if (string.Equals(process.MainModule?.FileName, ThatPetService.ExePath, StringComparison.OrdinalIgnoreCase))
                    processes[(uint)process.Id] = process.StartTime.ToUniversalTime().Ticks;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        PetCounterNative.EnumWindows((window, _) =>
        {
            PetCounterNative.GetWindowThreadProcessId(window, out uint pid);
            // Only visible layered pet/bubble windows; settings and welcome windows stay usable.
            if (processes.TryGetValue(pid, out long created) && PetCounterNative.IsWindowVisible(window) &&
                (PetCounterNative.GetWindowLongPtr(window, -20).ToInt64() & 0x80000) != 0)
            { hiddenPets[window] = (pid, created); PetCounterNative.ShowWindow(window, 0); }
            return true;
        }, 0);
    }
    private void RestorePets()
    {
        foreach (var (window, original) in hiddenPets)
            try
            {
                PetCounterNative.GetWindowThreadProcessId(window, out uint pid);
                using var process = Process.GetProcessById((int)pid);
                if (pid == original.Pid && process.StartTime.ToUniversalTime().Ticks == original.Started) PetCounterNative.ShowWindow(window, 4);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        hiddenPets.Clear();
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true; processTimer.Dispose(); inputTimer.Dispose(); RestorePets(); overlay?.Dispose(); Flush();
    }
}

internal static class PetCounterNative
{
    internal static bool Down(int key) => GetAsyncKeyState(key) < 0;
    internal delegate bool EnumWindowsProc(nint window, nint state);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool EnumWindows(EnumWindowsProc callback, nint state);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] internal static extern nint GetWindowLongPtr(nint window, int index);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool ShowWindow(nint window, int command);
}
