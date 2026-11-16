using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ChronosWidgets;
public enum WidgetKind
{
    NextClass,
    Today,
    Device,
    Website,
    Projects,
    News,
    Entries,
    ClockWeather,
    Alerts
}

public sealed class WidgetConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public WidgetKind Kind { get; set; }
    public string Binding { get; set; } = "";
    public string Filter { get; set; } = "";
    public string Title { get; set; } = "";
    public string Monitor { get; set; } = "";
    public double X { get; set; } = 24;
    public double Y { get; set; } = 24;
    public double Width { get; set; } = 320;
    public double Height { get; set; } = 224;
    public double? Transparency { get; set; }
    public string? Theme { get; set; }
    public bool? Dark { get; set; }
    public bool Locked { get; set; }
    public bool Topmost { get; set; }
    public bool ClickThrough { get; set; }

    public WidgetConfig Copy() => JsonSerializer.Deserialize<WidgetConfig>(JsonSerializer.Serialize(this, Json.Options), Json.Options)!;
    public static string Name(WidgetKind k) => k switch
    {
        WidgetKind.NextClass => "当前／下一节课",
        WidgetKind.Today => "今日课表",
        WidgetKind.Device => "设备监控",
        WidgetKind.Website => "网站与证书",
        WidgetKind.Projects => "项目进展",
        WidgetKind.News => "AI 资讯",
        WidgetKind.Entries => "常用入口",
        WidgetKind.ClockWeather => "时间与天气",
        _ => "提醒中心"
    };
}

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 2;
    public List<ScreenLayout> Screens { get; set; } = new();
    public string Theme { get; set; } = "macaron";
    public bool Dark { get; set; }
    public bool FollowSystemAppearance { get; set; }
    public double Transparency { get; set; } = 25;
    public bool Snap { get; set; } = true;
    public bool PowerSaving { get; set; }
    public bool AvoidFullscreen { get; set; } = true;
    public List<WidgetConfig> Widgets { get; set; } = new();

    public void Validate()
    {
        if (SchemaVersion != 1 && SchemaVersion != 2)
            throw new FormatException("布局版本不受支持");
        SchemaVersion = 2;
        if (Screens == null || Screens.Count > 32) throw new FormatException("显示器布局无效");
        foreach (var screen in Screens)
        {
            if (screen == null || screen.Monitor == null || screen.Monitor.Length > 512 || screen.Exclusions == null || screen.Exclusions.Count > 100) throw new FormatException("避让布局无效");
            screen.Page = Math.Clamp(screen.Page, 0, 49);
            if (!double.IsFinite(screen.ContentScale) || screen.ContentScale < .65 || screen.ContentScale > 1.25) throw new FormatException("组件缩放无效");
            foreach (var z in screen.Exclusions)
                if (z == null || new[] {z.X,z.Y,z.Width,z.Height}.Any(v => !double.IsFinite(v)) || z.X < 0 || z.Y < 0 || z.Width <= 0 || z.Height <= 0 || z.X+z.Width > 1.000001 || z.Y+z.Height > 1.000001) throw new FormatException("避让区域超出屏幕");
        }
        if (Screens.Select(s => s.Monitor).Distinct().Count() != Screens.Count) throw new FormatException("显示器布局重复");
        if (!Themes.Ids.Contains(Theme) || !double.IsFinite(Transparency))
            throw new FormatException("外观配置无效");
        Transparency = Math.Clamp(Transparency, 0, 100);
        if (Widgets == null)
            throw new FormatException("组件列表为空");
        if (Widgets.Count > 50)
            throw new FormatException("最多添加 50 个组件");
        var ids = new HashSet<string>();
        foreach (var w in Widgets)
        {
            if (w == null || w.Binding == null || w.Filter == null || w.Title == null || w.Monitor == null)
                throw new FormatException("组件配置为空");
            if (!Enum.IsDefined(w.Kind) || string.IsNullOrWhiteSpace(w.Id) || w.Id.Length > 80 || !ids.Add(w.Id))
                throw new FormatException("组件标识无效或重复");
            if (new[]
            {
                w.X,
                w.Y,
                w.Width,
                w.Height
            }.Any(x => !double.IsFinite(x)))
                throw new FormatException("组件位置无效");
            w.Width = Math.Clamp(w.Width, 240, 1200);
            w.Height = Math.Clamp(w.Height, 144, 1000);
            w.X = Math.Clamp(w.X, -20000, 20000);
            w.Y = Math.Clamp(w.Y, -20000, 20000);
            if (w.Transparency is double t)
            {
                if (!double.IsFinite(t))
                    throw new FormatException("透明度无效");
                w.Transparency = Math.Clamp(t, 0, 100);
            }

            if (w.Theme != null && !Themes.Ids.Contains(w.Theme))
                w.Theme = null;
            if (w.Binding.Length > 256 || w.Filter.Length > 256 || w.Title.Length > 80 || w.Monitor.Length > 512)
                throw new FormatException("组件配置过长");
        }
    }
}

public sealed record LoginSecret(string Origin, string Username, string Password, string Cookie = "", string Csrf = "");
public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    public static JsonObject Obj(this JsonNode? n, string key) => n?[key] as JsonObject ?? new();
    public static List<JsonObject> Rows(this JsonNode? n, string key) => (n?[key] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
    public static string S(this JsonNode? n, string key, string fallback = "")
    {
        try
        {
            return n?[key]?.ToString() ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }

    public static double N(this JsonNode? n, string key, double fallback = 0) => double.TryParse(n.S(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : fallback;
    public static bool B(this JsonNode? n, string key) => n.S(key).Equals("true", StringComparison.OrdinalIgnoreCase);
    public static string Percent(this JsonNode? n, string key) => n?[key] == null ? "—" : n.N(key).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    public static string Bytes(double value)
    {
        var u = new[]
        {
            "B",
            "KB",
            "MB",
            "GB",
            "TB"
        };
        int i = 0;
        while (value >= 1024 && i < 4)
        {
            value /= 1024;
            i++;
        }

        return value.ToString(i >= 2 ? "0.#" : "0", CultureInfo.InvariantCulture) + " " + u[i];
    }

    public static readonly TimeZoneInfo China = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
    public static DateTimeOffset Now => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, China);

    public static DateTimeOffset? Time(this JsonNode? n, string key) => DateTimeOffset.TryParse(n.S(key), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? TimeZoneInfo.ConvertTime(d, China) : null;
    public static string Clock(this JsonNode? n, string key) => n.Time(key)?.ToString("HH:mm") ?? "待定";
    public static string Updated(double unix) => unix > 0 ? TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds((long)unix), China).ToString("MM-dd HH:mm:ss") : "尚未同步";
    public static bool Timed(JsonObject e) => !e.B("untimed") && !e.B("all_day") && e.Time("start") != null && e.Time("end") != null;
    public static (JsonObject? Current, JsonObject? Next) Schedule(JsonObject calendar, DateTimeOffset now)
    {
        var events = calendar.Rows("events").Where(Timed).OrderBy(e => e.Time("start")).ToList();
        return (events.FirstOrDefault(e => e.Time("start") <= now && e.Time("end") > now), events.FirstOrDefault(e => e.Time("start") > now));
    }

    public static bool Attention(JsonObject p) => p.S("state") == "open" && (p.S("ci") == "failure" || new[]
    {
        "changes_requested",
        "requested"
    }.Contains(p.S("review")));
    public static string State(string s) => s switch
    {
        "up" or "success" => "正常",
        "down" or "failure" => "异常",
        "open" => "进行中",
        "merged" => "已合并",
        "closed" => "已关闭",
        "approved" => "已批准",
        "requested" => "待审阅",
        "changes_requested" => "需修改",
        "pending" or "checking" => "待确认",
        "none" => "无检查",
        "unavailable" => "不可读取",
        _ => "未知"
    };
}
