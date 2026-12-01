using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ChronosWidgets;
public static class WidgetRenderer
{
    public static FrameworkElement BuildMicro(WidgetConfig w,DataHub hub,Skin s,Action details,bool iconOnly)
    {
        string title=Title(w,hub),summary="等待同步";
        var data=hub.Overview;
        if(w.Kind==WidgetKind.Device){var node=data.Rows("nodes").FirstOrDefault(n=>n.S("id")==w.Binding);summary=node==null?"设备未绑定":$"CPU {node.Percent("cpu")} · 内存 {node.Percent("mem")} · 磁盘 {node.Percent("disk")}";}
        else if(w.Kind==WidgetKind.ClockWeather)summary=Json.Now.ToString("HH:mm:ss");
        else if(w.Kind is WidgetKind.NextClass or WidgetKind.Today){var schedule=Json.Schedule(data.Obj("calendar"),Json.Now);var next=schedule.Current??schedule.Next;summary=next==null?"暂无课程":next.Clock("start")+" "+next.S("title");}
        else if(w.Kind==WidgetKind.Website){var rows=data.Obj("services").Rows("items");summary=rows.Count(x=>x.Obj("data").S("status")=="up")+" / "+rows.Count+" 正常";}
        else summary=WidgetConfig.Name(w.Kind)+" · 点击查看";
        var body=new Grid();
        if(iconOnly)body.Children.Add(UI.Icon(UI.IconFor(w.Kind),s,16));
        else {var text=UI.Text(summary,s,10,true);text.TextWrapping=TextWrapping.NoWrap;text.VerticalAlignment=VerticalAlignment.Center;body.Children.Add(text);}
        var button=UI.Button("",s,details);button.Content=body;button.MinHeight=0;button.Padding=new(0);button.Margin=new(0);button.BorderThickness=new(0);button.Background=Brushes.Transparent;button.ToolTip=title+"\n"+summary;
        return button;
    }
    public static string Title(WidgetConfig w, DataHub hub) => w.Title != "" ? w.Title : w.Kind == WidgetKind.Device ? hub.Overview.Rows("nodes").FirstOrDefault(n => n.S("id") == w.Binding)?.S("name") ?? "设备监控" : w.Kind == WidgetKind.Website && w.Binding != "" ? hub.Overview.Obj("services").Rows("items").FirstOrDefault(n => n.S("id") == w.Binding)?.S("name") ?? "网站与证书" : WidgetConfig.Name(w.Kind);
    public static bool IsList(WidgetKind kind) => kind is WidgetKind.Today or WidgetKind.Website
        or WidgetKind.Projects or WidgetKind.News or WidgetKind.Entries or WidgetKind.Alerts;

    static System.Collections.Generic.IEnumerable<JsonObject> EntryRows(WidgetConfig w, JsonObject overview) =>
        overview.Rows("entries")
            .Where(e => w.Binding == "" || (w.Binding == "pinned" ? e.B("pinned") : e.S("group") == w.Binding))
            .OrderByDescending(e => e.B("pinned"));

    public static string Counter(WidgetConfig w, DataHub hub)
    {
        var overview = hub.Overview;
        return w.Kind switch
        {
            WidgetKind.News => Count(overview.Obj("news").Obj("data").Rows("items").Count(n => w.Binding == "" || n.S("category") == w.Binding)),
            WidgetKind.Website when w.Binding == "" => Count(overview.Obj("services").Rows("items").Count),
            WidgetKind.Entries => Count(EntryRows(w, overview).Count()),
            _ => ""
        };
        static string Count(int size) => size > 0 ? size.ToString() : "";
    }

    public static FrameworkElement Build(WidgetConfig w, DataHub hub, Skin s, Action details)
    {
        var root = new StackPanel
        {
            ClipToBounds = true
        };
        bool small = w.Height < 230 || w.Width < 260;
        bool list = IsList(w.Kind);
        Action Link(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            uri.Scheme is "https" or "http" && uri.UserInfo == "" ? () => UI.Open(url) : details;
        void AddRow(string title, string subtitle, string icon, Action action,
            string? badge = null, Brush? badgeBrush = null, string? badgeTip = null)
        {
            root.Children.Add(UI.ListRow(title, subtitle, icon, s, action, badge, badgeBrush, badgeTip));
        }
        void Text(string t, double size = 13, bool bold = false, bool muted = false, int lines = 2)
        {
            var x = UI.Text(t, s, Math.Max(12,size), bold, muted);
            x.MaxHeight = lines * size * 1.5;
            x.Margin = new(0, 0, 0, 4);
            x.ToolTip = t;
            root.Children.Add(x);
        }

        if (!hub.Connected)
        {
            Text("连接你的工作台", 17, true);
            Text("从托盘打开管理器，或体验虚构演示。", 12, false, true);
            return root;
        }

        var overview = hub.Overview;
        string required = w.Kind switch
        {
            WidgetKind.NextClass or WidgetKind.Today => "calendar",
            WidgetKind.Device => "nodes",
            WidgetKind.Website => "services",
            WidgetKind.Projects => "github",
            WidgetKind.News => "news",
            WidgetKind.Entries => "entries",
            WidgetKind.ClockWeather => "weather",
            _ => "alerts"
        };
        if (!overview.ContainsKey(required))
        {
            Text("正在读取工作台数据…", 15, true);
            Text("首次同步完成后显示内容；读取失败请查看底部状态。", 11, false, true);
            return root;
        }

        if (w.Kind is WidgetKind.NextClass or WidgetKind.Today && overview.Obj("calendar").Rows("sources").Count == 0 && overview.Obj("calendar").Rows("events").Count == 0)
        {
            Text("尚未配置课表", 15, true);
            Text("请在工作台网页添加日历订阅。", 11, false, true);
            return root;
        }

        switch (w.Kind)
        {
            case WidgetKind.NextClass:
            {
                var countdown = UI.Text("", s, 10, true);
                var title = UI.Text("", s, small ? 14 : 17, true);
                title.MaxHeight = small ? 25 : 62;
                var time = UI.Text("", s, 11);
                var room = UI.Text("", s, 11, false, true);
                time.LineHeight = room.LineHeight = 14;
                room.TextWrapping = TextWrapping.NoWrap;
                countdown.Foreground = s.Accent;
                countdown.FontWeight = FontWeights.SemiBold;
                root.Children.Add(countdown);
                root.Children.Add(title);
                root.Children.Add(time);
                root.Children.Add(room);
                Action update = () =>
                {
                    var cal = hub.Overview.Obj("calendar");
                    var schedule = Json.Schedule(cal, Json.Now);
                    var target = schedule.Current ?? schedule.Next;
                    bool bad = cal.Rows("sources").Any(x => x.S("status") != "ok");
                    if (target == null)
                    {
                        title.Text = bad ? "暂不能确认课程" : "暂无后续课程";
                        time.Text = bad ? "保留上次同步结果" : "请留意订阅更新";
                        room.Text = "";
                        countdown.Text = "";
                        return;
                    }

                    var finish = schedule.Current != null;
                    var moment = target.Time(finish ? "end" : "start")!.Value;
                    var remaining = moment - Json.Now;
                    var minutes = Math.Max(0, (int)Math.Ceiling(remaining.TotalMinutes));
                    countdown.Text = (finish ? "上课中 · 距下课 " : "距上课 ") + (minutes >= 1440 ? minutes / 1440 + " 天" : minutes >= 60 ? minutes / 60 + " 小时 " + minutes % 60 + " 分钟" : minutes + " 分钟");
                    title.Text = target.S("title");
                    title.ToolTip = title.Text;
                    time.Text = (target.S("date") != Json.Now.ToString("yyyy-MM-dd") ? target.Time("start")?.ToString("M月d日 ") : "") + target.Clock("start") + "—" + target.Clock("end");
                    room.Text = target.S("location", "地点待定") + (bad ? " · 同步异常" : "");
                };
                root.Tag = update;
                update();
                break;
            }

            case WidgetKind.Today:
            {
                var cal = overview.Obj("calendar");
                var today = cal.Rows("events").Where(e => e.S("date") == Json.Now.ToString("yyyy-MM-dd")).OrderBy(e => e.S("start")).ToList();
                if (today.Count == 0)
                    Text(cal.Rows("sources").Any(x => x.S("status") != "ok") ? "同步异常，暂不能确认今日安排" : "今日无课 · 查看下一门课", 14, true);
                foreach (var c in today)
                    AddRow(c.S("title"), c.S("location", "地点待定"), "calendar", details,
                        c.B("untimed") ? "待定" : c.B("all_day") ? "全天" : c.Clock("start"), s.Accent);
                break;
            }

            case WidgetKind.Device:
            {
                var node = overview.Rows("nodes").FirstOrDefault(n => n.S("id") == w.Binding);
                if (node == null)
                {
                    Text(w.Binding == "" ? "请选择一台设备" : overview.ContainsKey("nodes") ? "设备已删除或不可用" : "正在读取设备", 15, true);
                    Text("在组件设置中重新选择，数据不会自动切换到其他设备。", 11, false, true);
                    break;
                }

                var row = new Grid();
                for (int i = 0; i < 3; i++)
                    row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
                var metrics = new[]
                {
                    ("CPU", "cpu"),
                    ("内存", "mem"),
                    ("磁盘", "disk")
                };
                for (int i = 0; i < 3; i++)
                {
                    var p = new StackPanel();
                    p.Children.Add(UI.Text(metrics[i].Item1, s, 10, false, true));
                    string metric = w.Width < 230 && node[metrics[i].Item2] != null ? node.N(metrics[i].Item2).ToString("0", System.Globalization.CultureInfo.InvariantCulture)+"%" : node.Percent(metrics[i].Item2);
                    var value = UI.Text(metric, s, w.Width < 140 ? 12 : 16, true);
                    value.FontFamily = s.NumericFont;
                    value.TextWrapping = TextWrapping.NoWrap;
                    value.LineHeight = value.FontSize * 1.2;
                    p.Children.Add(value);
                    if (w.Width >= 145 && w.Height >= 102)
                    {
                        double fraction = Math.Clamp(node.N(metrics[i].Item2), 0, 100) / 100;
                        var track = new Grid { Height = 3, Margin = new(0, 2, 7, 3) };
                        track.ColumnDefinitions.Add(new() { Width = new GridLength(fraction, GridUnitType.Star) });
                        track.ColumnDefinitions.Add(new() { Width = new GridLength(1 - fraction, GridUnitType.Star) });
                        track.Children.Add(new Border { Background = s.Tint, CornerRadius = new(2) });
                        Grid.SetColumnSpan(track.Children[0], 2);
                        track.Children.Add(new Border { Background = s.Accent, CornerRadius = new(2) });
                        p.Children.Add(track);
                    }
                    Grid.SetColumn(p, i);
                    row.Children.Add(p);
                }

                root.Children.Add(row);
                if (!small)
                {
                    Text((node.S("status") == "online" ? "在线" : "离线 · 上次读数") + " · ↓ " + Json.Bytes(node.N("rx")) + "/s · ↑ " + Json.Bytes(node.N("tx")) + "/s", 11, false, true);
                    var path = DataHub.History(w.Binding, "24h");
                    var points = hub.Cached(path).Rows("points");
                    root.Children.Add(new Chart(points, s) { Height = Math.Max(24, Math.Min(65, w.Height - 160)) });
                    Text(hub.Errors.ContainsKey(path) ? "24h 历史同步失败" : "24h · CPU / 内存", 10, false, true);
                }
                else
                    Text(node.S("status") == "online" ? "在线" : "离线 · 保留最后读数", 10, false, true);
                break;
            }

            case WidgetKind.Website:
            {
                var sites = overview.Obj("services").Rows("items")
                    .Where(site => w.Binding == "" || site.S("id") == w.Binding)
                    .OrderBy(site => site.Obj("data").N("cert_expires", double.MaxValue)).ToList();
                if (sites.Count == 0)
                    Text(w.Binding == "" ? "尚未配置监测网站" : "网站已删除或不可用", 13, true);
                else
                    foreach (var site in sites)
                    {
                        var data = site.Obj("data");
                        var expires = data.N("cert_expires");
                        var days = Math.Floor((expires - DateTimeOffset.UtcNow.ToUnixTimeSeconds()) / 86400);
                        string certificate = expires <= 0 ? "待检查" : days < 0 ? "已过期" : $"{days:0} 天";
                        var tone = expires <= 0 ? s.Muted : days < 0 ? s.Danger : days <= 30 ? s.Warning : s.Good;
                        AddRow(site.S("name"), Json.State(data.S("status")) + " · " + data.S("ms", "—") + " ms",
                            "network", details, certificate, tone, "证书剩余时间");
                    }
                break;
            }

            case WidgetKind.Projects:
            {
                var source = overview.Obj("github");
                var data = source.Obj("data");
                var prs = data.Rows("prs").Where(p => w.Binding == "" || p.S("repo") == w.Binding)
                    .Where(p => w.Filter == "open" ? p.S("state") == "open" : w.Filter == "attention" ? Json.Attention(p) : true).ToList();
                foreach (var pr in prs)
                    AddRow(pr.S("title"), pr.S("repo") + " · " + Json.State(pr.S("state")), "github", Link(pr.S("url")));
                if (prs.Count == 0 && w.Filter == "")
                    foreach (var repo in data.Rows("repos").Where(r => w.Binding == "" || r.S("full_name") == w.Binding))
                        AddRow(repo.S("name"), repo.S("language") + " · ★ " + repo.N("stargazers_count"), "github", Link(repo.S("html_url")));
                if (root.Children.Count == 0)
                    Text(source.S("status") == "ok" ? "没有匹配的项目进展" : "GitHub 等待同步", 13, true);
                break;
            }

            case WidgetKind.News:
            {
                var source = overview.Obj("news");
                var data = source.Obj("data");
                var rows = data.Rows("items").Where(n => w.Binding == "" || n.S("category") == w.Binding);
                foreach (var n in rows)
                    AddRow(n.S("title"), n.S("category") + " · " + n.S("source"), "news", Link(n.S("url")));
                if (root.Children.Count == 0)
                    Text(source.S("status") == "ok" ? "当前分类暂无资讯" : "资讯同步尚未完成", 13, true);
                break;
            }

            case WidgetKind.Entries:
            {
                var rows = EntryRows(w, overview);
                foreach (var entry in rows)
                    AddRow(entry.S("name"), entry.S("group"), entry.S("icon_id", "console"), Link(entry.S("url")));
                if (root.Children.Count == 0)
                    Text("此分类尚无入口", 13, true);
                break;
            }

            case WidgetKind.ClockWeather:
            {
                var clock = UI.Text("", s, small ? 19 : 22, true);
                clock.FontFamily = s.NumericFont;
                var date = UI.Caption("", s);
                if (small)
                {
                    clock.LineHeight = 27;
                    date.FontSize = 10;
                    date.LineHeight = 12;
                }

                root.Children.Add(clock);
                root.Children.Add(date);
                var weather = overview.Obj("weather").Obj("data");
                Text(weather.S("city", "天气") + "  " + weather.S("temperature", "—") + "°  " + weather.S("condition", "等待同步"), small ? 10 : 15, true);
                if (!small)
                    Text(weather.S("low", "—") + "° / " + weather.S("high", "—") + "° · " + weather.S("wind_direction"), 12, false, true);
                Action update = () =>
                {
                    clock.Text = Json.Now.ToString("HH:mm:ss");
                    date.Text = Json.Now.ToString(w.Width < 230 ? "M月d日 ddd" : "yyyy年M月d日 dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
                };
                root.Tag = update;
                update();
                break;
            }

            case WidgetKind.Alerts:
            {
                var alerts = overview.Rows("alerts").Where(a => a["resolved"] == null).OrderByDescending(a => a.N("created")).ToList();
                Text(alerts.Count > 0 ? alerts.Count + " 项需要关注" : "暂无未恢复异常", small ? 16 : 20, true);
                foreach (var a in alerts)
                    AddRow(a.S("title"), Json.Updated(a.N("created")), "backup", details);
                break;
            }
        }

        if (root.Children.Count == 0)
            Text("暂无可显示的数据", 13, false, true);
        if (list) return UI.Scroll(root, s);
        root.MouseLeftButtonUp += (_, e) =>
        {
            if (!e.Handled && w.Kind != WidgetKind.Entries)
            {
                details();
                e.Handled = true;
            }
        };
        return root;
    }

    public static void UpdateClock(FrameworkElement? element, WidgetConfig w, DataHub hub)
    {
        if (hub.Connected && element?.Tag is Action update)
            update();
    }
}
