using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace VpnZapretSwitch;

internal sealed record QuotaWindow(string Title, double Remaining, DateTimeOffset? Reset, bool FiveHours);
internal sealed record CodexUsage(List<QuotaWindow> Windows, DateTimeOffset Checked, string? Error = null);

internal static class CodexLimits
{
    private static string? Field(JsonElement obj,string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key,out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;

    internal static List<QuotaWindow> Parse(JsonElement result)
    {
        var windows = new List<QuotaWindow>();
        void ReadBucket(JsonElement bucket,string id)
        {
            if (bucket.ValueKind != JsonValueKind.Object) return;
            foreach (string key in new[] { "primary", "secondary" })
            {
                if (!bucket.TryGetProperty(key,out var w) || w.ValueKind != JsonValueKind.Object ||
                    !w.TryGetProperty("usedPercent",out var u) || u.ValueKind != JsonValueKind.Number ||
                    !u.TryGetDouble(out double used) || !double.IsFinite(used) || used < 0) continue;
                int mins = w.TryGetProperty("windowDurationMins",out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetInt32(out int n) ? n : 0;
                DateTimeOffset? reset = w.TryGetProperty("resetsAt",out var t) && t.ValueKind == JsonValueKind.Number &&
                    t.TryGetInt64(out long s) && s is > 0 and <= 253402300799 ? DateTimeOffset.FromUnixTimeSeconds(s) : null;
                string period = mins switch {
                    10080 => "Неделя", 1440 => "Сутки", <= 0 => key == "primary" ? "Основной" : "Дополнительный",
                    _ when mins % 1440 == 0 => $"{mins / 1440} дн.",
                    _ when mins % 60 == 0 => $"{mins / 60} ч", _ => $"{mins} мин"
                };
                if (id is not ("" or "codex")) period = (Field(bucket,"limitName") ?? id) + " · " + period;
                windows.Add(new(period, Math.Max(0,100-used), reset, mins == 300 && id is "" or "codex"));
            }
        }
        if (result.TryGetProperty("rateLimitsByLimitId",out var buckets) && buckets.ValueKind == JsonValueKind.Object)
            foreach (var item in buckets.EnumerateObject().OrderByDescending(x => x.Name == "codex")) ReadBucket(item.Value,item.Name);
        if (windows.Count == 0 && result.TryGetProperty("rateLimits",out var fallback)) ReadBucket(fallback, Field(fallback,"limitId") ?? "");
        return windows;
    }
}
