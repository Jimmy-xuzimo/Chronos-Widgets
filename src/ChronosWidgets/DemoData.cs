using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ChronosWidgets;
public static class DemoData
{
    static JsonObject O(object o) => (JsonSerializer.SerializeToNode(o) as JsonObject)!;
    static JsonObject Source(object data) => O(new { data, status = "ok", updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), attempted = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), error = (string? )null });
    public static JsonObject Get(string path)
    {
        var now = Json.Now;
        var today = now.ToString("yyyy-MM-dd");
        var nodes = new[]
        {
            new
            {
                id = "server",
                name = "示例云服务器",
                kind = "server",
                cpu = 16,
                mem = 42,
                disk = 38,
                cores = 4,
                memory = 8L * 1024 * 1024 * 1024,
                rx = 24576,
                tx = 8192,
                status = "online",
                updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                uptime = 86400 * 8
            },
            new
            {
                id = "nas-demo",
                name = "示例 NAS",
                kind = "nas",
                cpu = 8,
                mem = 31,
                disk = 62,
                cores = 4,
                memory = 8L * 1024 * 1024 * 1024,
                rx = 65536,
                tx = 16384,
                status = "online",
                updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                uptime = 86400 * 12
            },
            new
            {
                id = "pc-demo",
                name = "示例电脑",
                kind = "windows",
                cpu = 24,
                mem = 53,
                disk = 45,
                cores = 8,
                memory = 16L * 1024 * 1024 * 1024,
                rx = 16384,
                tx = 4096,
                status = "online",
                updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                uptime = 86400 * 2
            }
        };
        var events = Enumerable.Range(0, 12).Select(i =>
        {
            var start = i == 0 ? now.AddMinutes(-15) : now.Date.AddDays((i + 1) / 2).AddHours(i % 2 == 0 ? 9 : 14);
            var d = new DateTimeOffset(start.DateTime, now.Offset);
            return new
            {
                id = "example-course-" + i,
                uid = "example-" + i,
                calendar = "示例课表",
                calendar_id = "demo",
                date = d.ToString("yyyy-MM-dd"),
                title = new[]
                {
                    "交互设计基础",
                    "信息可视化",
                    "创意工作坊"
                }[i % 3],
                start = d.ToString("O"),
                end = d.AddMinutes(90).ToString("O"),
                all_day = false,
                untimed = i == 7,
                location = i % 2 == 0 ? "设计楼 A302" : "教学楼 B206",
                teacher = "示例教师",
                periods = "示例节次",
                description = "这是虚构课程，仅用于离线界面演示。",
                warning = i == 7 ? "时间待确认" : ""
            };
        }).ToArray();
        var calendar = O(new { events, sources = new[] { new { id = "demo", name = "示例课表", status = "ok", updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() } }, timezone = "Asia/Shanghai", semester_start = now.Year + "-08-31", semester_weeks = 20 });
        var services = O(new { items = Enumerable.Range(0, 5).Select(i => new { id = "site-" + i, name = new[] { "项目主页", "资讯站", "文件服务", "开发文档", "示例 API" }[i], url = "https://example.com", data = new { status = i == 4 ? "down" : "up", code = i == 4 ? 503 : 200, ms = 42 + i * 11, cert_expires = DateTimeOffset.UtcNow.AddDays(18 + i * 17).ToUnixTimeSeconds() }, status = "ok", updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }), probe_location = "服务器探测" });
        var github = Source(new { user = "example", repos = Enumerable.Range(0, 4).Select(i => new { name = new[] { "workspace", "calendar-kit", "tiny-agent", "design-tokens" }[i], full_name = "example/" + new[] { "workspace", "calendar-kit", "tiny-agent", "design-tokens" }[i], html_url = "https://example.com", description = "示例：构建清晰流畅的个人工作空间。", language = new[] { "C#", "TypeScript", "Python", "Kotlin" }[i], stargazers_count = 24 + i * 8, open_issues_count = i, pushed_at = now.ToString("O") }), prs = new[] { new { id = 1, number = 12, repo = "example/workspace", title = "示例：完善桌面组件与多屏布局", url = "https://example.com", state = "open", ci = "success", review = "requested" }, new { id = 2, number = 8, repo = "example/tiny-agent", title = "示例：新增 NAS 独立历史曲线", url = "https://example.com", state = "merged", ci = "success", review = "approved" } }, releases = new System.Collections.Generic.Dictionary<string, object> { { "example/workspace", new { tag_name = "v1.0.0", html_url = "https://example.com", published_at = now.ToString("O") } } } });
        var newsDate = path.Contains("date=") ? Uri.UnescapeDataString(path.Split("date=")[1]) : today;
        var news = Source(new { date = newsDate, dates = new[] { today, now.AddDays(-1).ToString("yyyy-MM-dd"), now.AddDays(-2).ToString("yyyy-MM-dd") }, items = Enumerable.Range(0, 9).Select(i => new { title = new[] { "示例：让工具更贴近日常工作流", "示例：值得关注的开源项目与设计", "示例：多模态研究与实践笔记" }[i % 3], category = new[] { "产品设计", "开源工具", "研究前沿" }[i % 3], source = "示例日报", published = newsDate, url = "https://example.com/article/" + i }) });
        var entries = Enumerable.Range(0, 12).Select(i => new { id = "entry-" + i, name = new[] { "主页", "GitHub", "课表", "网盘", "AI 助手", "邮箱", "文档", "NAS 内网", "作品集", "资讯", "自动化", "NAS 外网" }[i], group = i % 2 == 0 ? "常用" : "工具", pinned = i < 6, url = "https://example.com/entry/" + i, icon_id = new[] { "home", "github", "calendar", "drive", "ai", "mail", "docs", "nasLocal", "portfolio", "news", "flow", "nasRemote" }[i] }).ToArray();
        var weather = Source(new { city = "南京", temperature = 21, high = 24, low = 16, condition = "多云", condition_period = "今日", humidity = 62, wind_direction = "东风", wind_speed = 2.4, observed_at = now.ToString("O"), source = "虚构天气示例", forecast = Enumerable.Range(0, 5).Select(i => new { date = now.AddDays(i).ToString("yyyy-MM-dd"), high = 24 + i, low = 16 + i, day = "多云", night = "晴" }) });
        var alerts = O(new { items = new[] { new { id = 1, title = "示例 API 暂时不可用", detail = "虚构异常，用于提醒组件演示。", created = DateTimeOffset.UtcNow.AddMinutes(-8).ToUnixTimeSeconds(), resolved = (int? )null }, new { id = 2, title = "示例服务已恢复", detail = "虚构恢复记录。", created = DateTimeOffset.UtcNow.AddHours(-2).ToUnixTimeSeconds(), resolved = (int? )1 } } });
        if (path.StartsWith("/api/history"))
            return O(new { points = Enumerable.Range(0, 180).Select(i => new { ts = DateTimeOffset.UtcNow.AddMinutes(-1440 + i * 8).ToUnixTimeSeconds(), cpu = 18 + Math.Sin(i / 7.0) * 8, mem = 43 + Math.Sin(i / 21.0) * 4, rx = 24000 + Math.Sin(i / 9.0) * 12000, tx = 8000, disk = 38, read = 2048, write = 4096 }) });
        if (path.StartsWith("/api/stats"))
        {
            bool nas = path.Contains("nas-demo"), pc = path.Contains("pc-demo");
            return O(new { cpu = new { total = nas ? 8 : pc ? 24 : 16, percpu = new[] { 12, 18, 22, 14 } }, mem = new { percent = 42, used = 3.36 * 1024 * 1024 * 1024, total = 8L * 1024 * 1024 * 1024 }, swap = new { used = 0, total = 1024 * 1024 * 1024, percent = 0 }, net = new { rx = 24576, tx = 8192, conns = new { est = 24, lsn = 8 }, ifaces = new[] { new { name = "example0", addresses = new[] { "192.0.2.10" }, rx = 24576, tx = 8192, total_rx = 1024 * 1024 * 1024, total_tx = 536870912 } } }, disks = new[] { new { mount = "/", device = "Example Disk", percent = 38, used = 38L * 1024 * 1024 * 1024, total = 100L * 1024 * 1024 * 1024, io = new { r = 2048, w = 4096 } } }, system = new { os = nas ? "Linux NAS" : pc ? "Windows 11" : "Linux", cpu_model = "Example CPU", uptime = 86400 * 8, cpu_cores = 4, hostname = "example-node", load = new[] { .3, .4, .2 } }, processes = new[] { new { pid = 100, name = "example-service", cpu = 2.4, memory = 128 * 1024 * 1024 } }, source = new { status = "ok", updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() } });
        }

        if (path.StartsWith("/api/services/") && path.EndsWith("/history"))
            return O(new { availability = 99.3, checks = Enumerable.Range(0, 12).Select(i => new { ts = DateTimeOffset.UtcNow.AddMinutes(-i * 10).ToUnixTimeSeconds(), status = i == 4 ? "down" : "up", code = i == 4 ? 503 : 200, ms = 42 + i }) });
        return path switch
        {
            "/api/nodes" => O(new { items = nodes }),
            "/api/calendar" => calendar,
            "/api/services" => services,
            "/api/github" => github,
            "/api/weather" => weather,
            "/api/alerts" => alerts,
            _ when path.StartsWith("/api/news") => news,
            _ => O(new { nodes, calendar, services, github, news, entries, weather, alerts = alerts["items"], server_time = DateTimeOffset.UtcNow.ToUnixTimeSeconds() })};
    }
}
