using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace ChronosWidgets;
public sealed class DetailsWindow : Window
{
    readonly App _app;
    readonly WidgetConfig _config;
    readonly StackPanel _toolbar = new();
    readonly StackPanel _body = new();
    readonly TextBlock _status = new();
    readonly HashSet<string> _watch = new();
    readonly DockPanel _root = new();
    string _tab = "", _range = "24h", _query = "", _category = "", _newsDate = "", _website = "";
    DateTime _day = Json.Now.Date;
    string _calendarMode = "周课表";
    public string WidgetId => _config.Id;

    internal async System.Threading.Tasks.Task ValidateViews()
    {
        if (_config.Kind is WidgetKind.NextClass or WidgetKind.Today)
        {
            foreach (var mode in new[]
            {
                "每日",
                "周课表",
                "月历"
            }

            )
            {
                _calendarMode = mode;
                BuildToolbar();
                Render();
                UpdateLayout();
            }
        }

        if (_config.Kind == WidgetKind.Device)
        {
            foreach (var tab in new[]
            {
                "概况",
                "存储",
                "网络",
                "进程"
            }

            )
            {
                _tab = tab;
                BuildToolbar();
                Render();
                UpdateLayout();
            }

            foreach (var range in new[]
            {
                "1h",
                "24h",
                "7d",
                "30d"
            }

            )
            {
                _range = range;
                await _app.Hub.FetchAsync(DataHub.History(_config.Binding, range));
                Render();
            }
        }

        if (_config.Kind == WidgetKind.Projects)
        {
            foreach (var tab in new[]
            {
                "仓库",
                "Pull Request",
                "版本"
            }

            )
            {
                _tab = tab;
                BuildToolbar();
                Render();
                UpdateLayout();
            }
        }

        if (_config.Kind == WidgetKind.News)
        {
            _newsDate = Json.Now.AddDays(-1).ToString("yyyy-MM-dd");
            await _app.Hub.FetchAsync(NewsPath);
            BuildToolbar();
            Render();
        }

        if (_config.Kind == WidgetKind.Website)
        {
            _website = _app.Hub.Overview.Obj("services").Rows("items").First().S("id");
            await _app.Hub.FetchAsync("/api/services/" + Uri.EscapeDataString(_website) + "/history");
            Render();
        }
    }

    public DetailsWindow(App app, WidgetConfig config)
    {
        _app = app;
        _config = config.Copy();
        _category = config.Kind == WidgetKind.News ? config.Binding : "";
        _website = config.Kind == WidgetKind.Website ? config.Binding : "";
        Title = WidgetRenderer.Title(config, app.Hub) + " · Chronos";
        Width = 900;
        Height = 740;
        MinWidth = 560;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = _root;
        UI.StyleWindow(this);
        _root.Margin = new(24);
        DockPanel.SetDock(_toolbar, Dock.Top);
        _root.Children.Add(_toolbar);
        DockPanel.SetDock(_status, Dock.Bottom);
        _status.FontSize = 11;
        _status.Margin = new(0, 12, 0, 0);
        _status.TextWrapping = TextWrapping.Wrap;
        _root.Children.Add(_status);
        _root.Children.Add(new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new(0, 0, 10, 0) });
        Loaded += (_, _) =>
        {
            Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30);
            SetupWatch();
        };
        Closed += (_, _) =>
        {
            foreach (var path in _watch)
                _app.Hub.Unwatch(path);
            _app.Hub.Changed -= Changed;
        };
        _app.Hub.Changed += Changed;
        ApplyTheme();
    }

    void Changed(string path)
    {
        if (path is "/api/overview" or "all" || _watch.Contains(path))
        {
            if (!_app.Hub.Connected)
            {
                Close();
                return;
            }

            if (_config.Kind == WidgetKind.News && path == NewsPath)
                BuildToolbar();
            Render();
        }
    }

    string StatsPath => "/api/stats?node=" + Uri.EscapeDataString(_config.Binding);

    string NewsPath => "/api/news" + (_newsDate == "" ? "" : "?date=" + Uri.EscapeDataString(_newsDate));

    void SetupWatch()
    {
        foreach (var path in _watch)
            _app.Hub.Unwatch(path);
        _watch.Clear();
        void Add(string path, int seconds)
        {
            _watch.Add(path);
            _app.Hub.Watch(path, seconds);
        }

        switch (_config.Kind)
        {
            case WidgetKind.NextClass:
            case WidgetKind.Today:
                Add("/api/calendar", 60);
                break;
            case WidgetKind.Device:
                if (_config.Binding != "")
                {
                    Add(StatsPath, 10);
                    Add(DataHub.History(_config.Binding, _range), 60);
                }

                Add("/api/nodes", 10);
                break;
            case WidgetKind.Website:
                Add("/api/services", 60);
                if (_website != "")
                    Add("/api/services/" + Uri.EscapeDataString(_website) + "/history", 60);
                break;
            case WidgetKind.Projects:
                Add("/api/github", 300);
                break;
            case WidgetKind.News:
                Add(NewsPath, 300);
                break;
            case WidgetKind.Entries:
                Add("/api/overview", 300);
                break;
            case WidgetKind.ClockWeather:
                Add("/api/weather", 300);
                break;
            case WidgetKind.Alerts:
                Add("/api/alerts", 60);
                break;
        }
    }

    public void ApplyTheme()
    {
        Background = _app.Skin.Canvas;
        UI.UpdateTitleBar(this, _app.Settings.Dark);
        BuildToolbar();
        Render();
    }

    void BuildToolbar()
    {
        var s = _app.Skin;
        _toolbar.Children.Clear();
        _toolbar.Children.Add(UI.Text(WidgetRenderer.Title(_config, _app.Hub), s, 25, true));
        var commands = new WrapPanel
        {
            Margin = new(0, 8, 0, 12)
        };
        commands.Children.Add(UI.Button("在工作台打开 ↗", s, () =>
        {
            var route = _config.Kind switch
            {
                WidgetKind.NextClass or WidgetKind.Today => "calendar",
                WidgetKind.Device or WidgetKind.Website => "services",
                WidgetKind.Projects => "github",
                WidgetKind.News => "news",
                WidgetKind.Entries => "entries",
                _ => "home"
            };
            UI.Open(_app.Hub.Client?.Origin + "/#" + route);
        }));
        commands.Children.Add(UI.Button("刷新", s, _app.Hub.Refresh));
        _toolbar.Children.Add(commands);
        void Tabs(string[] names, string selected, Action<string> choose)
        {
            var row = new WrapPanel
            {
                Margin = new(0, 0, 0, 8)
            };
            foreach (var name in names)
            {
                var n = name;
                row.Children.Add(UI.Button(name, s, () =>
                {
                    choose(n);
                    BuildToolbar();
                    Render();
                }, name == selected));
            }

            _toolbar.Children.Add(row);
        }

        if (_config.Kind is WidgetKind.NextClass or WidgetKind.Today)
        {
            Tabs(new[] { "每日", "周课表", "月历" }, _calendarMode, v => _calendarMode = v);
            var row = new WrapPanel();
            row.Children.Add(UI.Button("‹", s, () => ChangeDay(-1)));
            var picker = new DatePicker
            {
                SelectedDate = _day,
                Width = 150,
                Margin = new(0, 0, 8, 6)
            };
            picker.SelectedDateChanged += (_, _) =>
            {
                if (picker.SelectedDate is DateTime d)
                {
                    _day = d.Date;
                    Render();
                }
            };
            row.Children.Add(picker);
            row.Children.Add(UI.Button("今天", s, () =>
            {
                _day = Json.Now.Date;
                BuildToolbar();
                Render();
            }));
            row.Children.Add(UI.Button("›", s, () => ChangeDay(1)));
            _toolbar.Children.Add(row);
        }

        if (_config.Kind == WidgetKind.Device)
        {
            Tabs(new[] { "概况", "存储", "网络", "进程" }, _tab == "" ? "概况" : _tab, v => _tab = v);
            Tabs(new[] { "1h", "24h", "7d", "30d" }, _range, v =>
            {
                _range = v;
                SetupWatch();
            });
        }

        if (_config.Kind == WidgetKind.Projects)
        {
            Tabs(new[] { "仓库", "Pull Request", "版本" }, _tab == "" ? "仓库" : _tab, v => _tab = v);
            Tabs(new[] { "全部", "进行中", "待关注" }, _config.Filter == "open" ? "进行中" : _config.Filter == "attention" ? "待关注" : "全部", v => _config.Filter = v == "进行中" ? "open" : v == "待关注" ? "attention" : "");
            Search(s, "搜索项目");
        }

        if (_config.Kind == WidgetKind.News)
        {
            var source = _app.Hub.Overview.Obj("news").Obj("data");
            var row = new WrapPanel();
            var choices = new List<Choice>
            {
                new("", "最新一期")
            };
            if (source["dates"] is JsonArray dates)
                choices.AddRange(dates.Select(d => new Choice(d?.ToString() ?? "", d?.ToString() ?? "")));
            var date = new ComboBox
            {
                ItemsSource = choices,
                SelectedItem = choices.FirstOrDefault(c => c.Id == _newsDate),
                MinWidth = 150,
                MinHeight = 34,
                Margin = new(0, 0, 10, 8)
            };
            date.SelectionChanged += (_, _) =>
            {
                if (date.SelectedItem is Choice c && c.Id != _newsDate)
                {
                    _newsDate = c.Id;
                    SetupWatch();
                    BuildToolbar();
                    Render();
                }
            };
            row.Children.Add(date);
            var cats = new List<Choice>
            {
                new("", "全部分类")
            };
            cats.AddRange(NewsData().Rows("items").Select(n => n.S("category")).Distinct().Select(c => new Choice(c, c)));
            var category = new ComboBox
            {
                ItemsSource = cats,
                SelectedItem = cats.FirstOrDefault(c => c.Id == _category),
                MinWidth = 150,
                MinHeight = 34,
                Margin = new(0, 0, 8, 8)
            };
            category.SelectionChanged += (_, _) =>
            {
                if (category.SelectedItem is Choice c)
                {
                    _category = c.Id;
                    Render();
                }
            };
            row.Children.Add(category);
            _toolbar.Children.Add(row);
            Search(s, "搜索资讯");
        }

        if (_config.Kind == WidgetKind.Entries)
            Search(s, "搜索入口");
    }

    void ChangeDay(int direction)
    {
        _day = _calendarMode == "月历" ? _day.AddMonths(direction) : _day.AddDays(direction * (_calendarMode == "周课表" ? 7 : 1));
        BuildToolbar();
        Render();
    }

    void Search(Skin s, string label)
    {
        var box = new TextBox
        {
            Text = _query,
            MinHeight = 36,
            Padding = new(9),
            FontSize = 14,
            Margin = new(0, 0, 0, 12),
            Background = s.Surface,
            Foreground = s.Ink,
            BorderBrush = s.Line
        };
        System.Windows.Automation.AutomationProperties.SetName(box, label);
        box.ToolTip = label;
        box.TextChanged += (_, _) =>
        {
            _query = box.Text;
            Render();
        };
        _toolbar.Children.Add(box);
    }

    JsonObject NewsData() => _newsDate == "" ? _app.Hub.Overview.Obj("news").Obj("data") : _app.Hub.Cached(NewsPath).Obj("data");
    void Render()
    {
        var s = _app.Skin;
        _body.Children.Clear();
        _status.Foreground = s.Muted;
        _status.Text = _app.Hub.Demo ? "全部为虚构数据，未连接真实设备" : _app.Hub.Status;
        var errors = _watch.Where(p => _app.Hub.Errors.ContainsKey(p)).Select(p => _app.Hub.Errors[p]).Distinct();
        if (errors.Any())
            _status.Text += " · " + string.Join("；", errors);
        switch (_config.Kind)
        {
            case WidgetKind.NextClass:
            case WidgetKind.Today:
                Calendar(s);
                break;
            case WidgetKind.Device:
                Device(s);
                break;
            case WidgetKind.Website:
                Websites(s);
                break;
            case WidgetKind.Projects:
                Projects(s);
                break;
            case WidgetKind.News:
                News(s);
                break;
            case WidgetKind.Entries:
                Entries(s);
                break;
            case WidgetKind.ClockWeather:
                Weather(s);
                break;
            case WidgetKind.Alerts:
                Alerts(s);
                break;
        }
    }

    void Empty(string text, Skin s)
    {
        _body.Children.Add(UI.Panel(UI.Text(text, s, 14, false, true), s, 24));
    }

    void Calendar(Skin s)
    {
        var cal = _app.Hub.Overview.Obj("calendar");
        var events = cal.Rows("events");
        bool stale = cal.Rows("sources").Any(x => x.S("status") != "ok");
        if (stale)
            _body.Children.Add(UI.Text("同步异常，以下保留上次读取的安排。", s, 13, true));
        StackPanel Day(DateTime date)
        {
            var p = new StackPanel();
            var rows = events.Where(e => e.S("date") == date.ToString("yyyy-MM-dd")).OrderBy(e => e.S("start")).ToList();
            p.Children.Add(UI.Text(date.ToString("M月d日 ddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN")) + " · " + rows.Count + " 项", s, 15, true));
            foreach (var course in rows)
            {
                var content = new StackPanel();
                UI.Pair(content, "时间", course.B("untimed") ? "时间待定" : course.B("all_day") ? "全天" : course.Clock("start") + "—" + course.Clock("end"), s);
                UI.Pair(content, "教室", course.S("location"), s);
                UI.Pair(content, "教师", course.S("teacher"), s);
                UI.Pair(content, "节次", course.S("periods"), s);
                UI.Pair(content, "订阅", course.S("calendar"), s);
                if (course.S("warning") != "")
                    content.Children.Add(UI.Text(course.S("warning"), s, 13, true));
                content.Children.Add(UI.Text(course.S("description", "暂无备注"), s, 13));
                p.Children.Add(new Expander { Header = (course.B("untimed") ? "待定" : course.B("all_day") ? "全天" : course.Clock("start")) + "  " + course.S("title"), Content = UI.Panel(content, s, 12), Foreground = s.Ink, FontSize = 14, Margin = new(0, 10, 0, 8), IsExpanded = _calendarMode == "每日" });
            }

            if (rows.Count == 0)
                p.Children.Add(UI.Caption(stale ? "暂不能确认当天安排" : "无课", s));
            return p;
        }

        if (_calendarMode == "周课表")
        {
            var first = _day.AddDays(-(((int)_day.DayOfWeek + 6) % 7));
            for (int i = 0; i < 7; i++)
                _body.Children.Add(UI.Panel(Day(first.AddDays(i)), s));
        }
        else if (_calendarMode == "月历")
        {
            _body.Children.Add(UI.Text(_day.ToString("yyyy年M月"), s, 20, true));
            var grid = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 7
            };
            foreach (var name in new[]
            {
                "一",
                "二",
                "三",
                "四",
                "五",
                "六",
                "日"
            }

            )
                grid.Children.Add(UI.Text(name, s, 13, true));
            var first = new DateTime(_day.Year, _day.Month, 1);
            first = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
            for (int i = 0; i < 42; i++)
            {
                var date = first.AddDays(i);
                int n = events.Count(e => e.S("date") == date.ToString("yyyy-MM-dd"));
                var b = UI.Button("", s, () =>
                {
                    _day = date;
                    BuildToolbar();
                    Render();
                }, date == _day);
                b.MinHeight = 58;
                b.Margin = new(2);
                var c = new StackPanel();
                c.Children.Add(UI.Text(date.Day.ToString(), s, 15, true));
                if (n > 0)
                    c.Children.Add(UI.Caption(n + " 课", s));
                b.Content = c;
                if (date.Month != _day.Month)
                    b.Opacity = .5;
                grid.Children.Add(b);
            }

            _body.Children.Add(grid);
            _body.Children.Add(UI.Panel(Day(_day), s));
        }
        else
            _body.Children.Add(UI.Panel(Day(_day), s));
    }

    void Device(Skin s)
    {
        var node = _app.Hub.Overview.Rows("nodes").FirstOrDefault(n => n.S("id") == _config.Binding);
        if (node == null)
        {
            Empty("设备尚未绑定、已删除或暂不可用，请在组件设置中重新选择。", s);
            return;
        }

        var data = _app.Hub.Cached(StatsPath);
        if (data.Count == 0)
        {
            Empty("正在读取设备详情…", s);
            return;
        }

        if (_tab is "" or "概况")
        {
            var p = new StackPanel();
            UI.Pair(p, "在线状态", node.S("status") == "online" ? "在线" : "离线，显示上次读数", s);
            UI.Pair(p, "CPU", data.Obj("cpu").Percent("total"), s);
            UI.Pair(p, "内存", data.Obj("mem").Percent("percent") + " · " + Json.Bytes(data.Obj("mem").N("used")) + " / " + Json.Bytes(data.Obj("mem").N("total")), s);
            UI.Pair(p, "Swap", data.Obj("swap").Percent("percent"), s);
            UI.Pair(p, "操作系统", data.Obj("system").S("os"), s);
            UI.Pair(p, "处理器", data.Obj("system").S("cpu_model"), s);
            UI.Pair(p, "运行时间", ((int)(data.Obj("system").N("uptime") / 86400)) + " 天 " + ((int)(data.Obj("system").N("uptime") / 3600) % 24) + " 小时", s);
            UI.Pair(p, "负载", data.Obj("system")["load"]?.ToJsonString() ?? "—", s);
            UI.Pair(p, "连接", data.Obj("net").Obj("conns").S("est", "—") + " 已建立 / " + data.Obj("net").Obj("conns").S("lsn", "—") + " 监听", s);
            _body.Children.Add(UI.Panel(p, s));
            var points = _app.Hub.Cached(DataHub.History(_config.Binding, _range)).Rows("points");
            UI.Section(_body, "CPU / 内存 · " + _range, s);
            _body.Children.Add(new Chart(points, s) { Height = 150 });
            if (points.Count < 2)
                _body.Children.Add(UI.Caption("历史尚未积累，或该范围暂时没有数据。", s));
            UI.Section(_body, "网络下载", s);
            _body.Children.Add(new Chart(points, s, "rx", false) { Height = 100 });
            UI.Section(_body, "磁盘写入", s);
            _body.Children.Add(new Chart(points, s, "write", false) { Height = 100 });
            if (data.Obj("cpu")["percpu"] is JsonArray cores)
            {
                UI.Section(_body, "每核 CPU", s);
                var grid = new System.Windows.Controls.Primitives.UniformGrid
                {
                    Columns = 4
                };
                for (int i = 0; i < cores.Count; i++)
                    grid.Children.Add(UI.Panel(UI.Text("C" + (i + 1) + "  " + cores[i] + "%", s, 13), s, 9));
                _body.Children.Add(grid);
            }
        }

        if (_tab == "存储")
            foreach (var disk in data.Rows("disks"))
            {
                var p = new StackPanel();
                p.Children.Add(UI.Text(disk.S("mount"), s, 20, true));
                UI.Pair(p, "设备", disk.S("device"), s);
                UI.Pair(p, "使用率", disk.Percent("percent"), s);
                UI.Pair(p, "容量", Json.Bytes(disk.N("used")) + " / " + Json.Bytes(disk.N("total")), s);
                UI.Pair(p, "读 / 写", Json.Bytes(disk.Obj("io").N("r")) + "/s / " + Json.Bytes(disk.Obj("io").N("w")) + "/s", s);
                _body.Children.Add(UI.Panel(p, s));
            }

        if (_tab == "网络")
            foreach (var net in data.Obj("net").Rows("ifaces"))
            {
                var p = new StackPanel();
                p.Children.Add(UI.Text(net.S("name"), s, 18, true));
                UI.Pair(p, "地址", net["addresses"]?.ToJsonString() ?? "—", s);
                UI.Pair(p, "下载 / 上传", Json.Bytes(net.N("rx")) + "/s / " + Json.Bytes(net.N("tx")) + "/s", s);
                UI.Pair(p, "累计", Json.Bytes(net.N("total_rx")) + " / " + Json.Bytes(net.N("total_tx")), s);
                _body.Children.Add(UI.Panel(p, s));
            }

        if (_tab == "进程")
            foreach (var process in data.Rows("processes"))
            {
                var p = new StackPanel();
                p.Children.Add(UI.Text(process.S("name"), s, 15, true));
                UI.Pair(p, "PID", process.S("pid"), s);
                UI.Pair(p, "CPU", process.Percent("cpu"), s);
                UI.Pair(p, "内存", Json.Bytes(process.N("memory")), s);
                _body.Children.Add(UI.Panel(p, s));
            }
    }

    void Websites(Skin s)
    {
        var rows = _app.Hub.Overview.Obj("services").Rows("items").Where(site => _website == "" || site.S("id") == _website).ToList();
        if (_config.Binding == "" && _website != "")
            _body.Children.Add(UI.Button("‹ 全部网站", s, () =>
            {
                _website = "";
                SetupWatch();
                Render();
            }));
        foreach (var site in rows)
        {
            var d = site.Obj("data");
            var p = new StackPanel();
            p.Children.Add(UI.Text(site.S("name"), s, 20, true));
            UI.Pair(p, "状态", Json.State(d.S("status")), s);
            UI.Pair(p, "HTTP", d.S("code", "—"), s);
            UI.Pair(p, "延迟", d.S("ms", "—") + " ms", s);
            UI.Pair(p, "证书到期", Json.Updated(d.N("cert_expires")), s);
            UI.Pair(p, "采集时间", Json.Updated(site.N("updated")), s);
            if (site.S("status") != "ok")
                p.Children.Add(UI.Caption("数据未同步，显示上次结果。", s));
            p.Children.Add(UI.Button("打开网站 ↗", s, () => UI.Open(site.S("url"))));
            if (_website == "")
            {
                p.Children.Add(UI.Button("故障历史", s, () =>
                {
                    _website = site.S("id");
                    SetupWatch();
                    Render();
                }));
            }
            else
            {
                var history = _app.Hub.Cached("/api/services/" + Uri.EscapeDataString(_website) + "/history");
                UI.Pair(p, "24h 可用率", history["availability"] == null ? "暂无数据" : history.S("availability") + "%", s);
                foreach (var c in history.Rows("checks").Take(150))
                    UI.Pair(p, Json.Updated(c.N("ts")), Json.State(c.S("status")) + " · HTTP " + c.S("code", "—") + " · " + c.S("ms", "—") + "ms", s);
            }

            _body.Children.Add(UI.Panel(p, s));
        }

        if (rows.Count == 0)
            Empty("没有匹配的网站，或监测对象已删除。", s);
    }

    void Projects(Skin s)
    {
        var source = _app.Hub.Overview.Obj("github");
        var data = source.Obj("data");
        if (source.S("status") != "ok")
            _body.Children.Add(UI.Text("来源受限或未同步，保留上次内容。", s, 13));
        if (_tab == "Pull Request")
        {
            foreach (var pr in data.Rows("prs").Where(p => (_config.Binding == "" || p.S("repo") == _config.Binding) && (p.S("title") + p.S("repo")).Contains(_query, StringComparison.OrdinalIgnoreCase)).Where(p => _config.Filter == "open" ? p.S("state") == "open" : _config.Filter == "attention" ? Json.Attention(p) : true))
            {
                var p = new StackPanel();
                p.Children.Add(UI.Text(pr.S("title"), s, 16, true));
                UI.Pair(p, "项目", pr.S("repo") + " #" + pr.S("number"), s);
                UI.Pair(p, "状态", Json.State(pr.S("state")), s);
                UI.Pair(p, "CI / 审阅", Json.State(pr.S("ci")) + " / " + Json.State(pr.S("review")), s);
                p.Children.Add(UI.Button("打开 PR ↗", s, () => UI.Open(pr.S("url"))));
                _body.Children.Add(UI.Panel(p, s));
            }
        }
        else if (_tab == "版本")
        {
            foreach (var release in data.Obj("releases"))
            {
                if (release.Value is not JsonObject r || (_config.Binding != "" && release.Key != _config.Binding))
                    continue;
                var p = new StackPanel();
                p.Children.Add(UI.Text(release.Key, s, 16, true));
                UI.Pair(p, "版本", r.S("tag_name"), s);
                UI.Pair(p, "发布时间", r.S("published_at"), s);
                p.Children.Add(UI.Button("发布页 ↗", s, () => UI.Open(r.S("html_url"))));
                _body.Children.Add(UI.Panel(p, s));
            }
        }
        else
            foreach (var repo in data.Rows("repos").Where(p => (_config.Binding == "" || p.S("full_name") == _config.Binding) && (p.S("name") + p.S("description")).Contains(_query, StringComparison.OrdinalIgnoreCase)))
            {
                var p = new StackPanel();
                p.Children.Add(UI.Text(repo.S("full_name"), s, 17, true));
                p.Children.Add(UI.Text(repo.S("description", "暂无描述"), s, 13));
                UI.Pair(p, "语言 / Star", repo.S("language", "—") + " / " + repo.S("stargazers_count"), s);
                p.Children.Add(UI.Button("打开仓库 ↗", s, () => UI.Open(repo.S("html_url"))));
                _body.Children.Add(UI.Panel(p, s));
            }

        if (_body.Children.Count == 0)
            Empty("没有匹配的项目或版本。", s);
    }

    void News(Skin s)
    {
        var data = NewsData();
        var rows = data.Rows("items").Where(n => (_category == "" || n.S("category") == _category) && (n.S("title") + n.S("source")).Contains(_query, StringComparison.OrdinalIgnoreCase));
        foreach (var item in rows.Take(300))
        {
            var p = new StackPanel();
            p.Children.Add(UI.Caption(item.S("category") + " · " + data.S("date"), s));
            p.Children.Add(UI.Text(item.S("title"), s, 17, true));
            p.Children.Add(UI.Caption(item.S("source") + " · " + item.S("published"), s));
            p.Children.Add(UI.Button("阅读原文 ↗", s, () => UI.Open(item.S("url"))));
            _body.Children.Add(UI.Panel(p, s));
        }

        if (_body.Children.Count == 0)
            Empty("当前日期或分类没有可显示的资讯，请留意同步状态。", s);
    }

    void Entries(Skin s)
    {
        var rows = _app.Hub.Overview.Rows("entries").Where(e => (_config.Binding == "" || (_config.Binding == "pinned" ? e.B("pinned") : e.S("group") == _config.Binding)) && (e.S("name") + e.S("group")).Contains(_query, StringComparison.OrdinalIgnoreCase)).OrderByDescending(e => e.B("pinned"));
        foreach (var e in rows)
        {
            var p = new StackPanel();
            p.Children.Add(UI.Icon(e.S("icon_id", "console"), s, 26));
            p.Children.Add(UI.Text(e.S("name"), s, 16, true));
            p.Children.Add(UI.Caption(e.S("group"), s));
            p.Children.Add(UI.Button("打开入口 ↗", s, () => UI.Open(e.S("url"))));
            _body.Children.Add(UI.Panel(p, s));
        }

        if (_body.Children.Count == 0)
            Empty("没有匹配的入口。", s);
    }

    void Weather(Skin s)
    {
        var source = _app.Hub.Overview.Obj("weather");
        var data = source.Obj("data");
        if (data.Count == 0)
        {
            Empty("天气尚未同步，请在工作台中配置地点。", s);
            return;
        }

        var p = new StackPanel();
        p.Children.Add(UI.Text(data.S("city") + " " + data.S("temperature", "—") + "°", s, 36, true));
        UI.Pair(p, "天气", data.S("condition_period") + " · " + data.S("condition"), s);
        UI.Pair(p, "实况时间", data.S("observed_at"), s);
        UI.Pair(p, "湿度", data.S("humidity", "—") + "%", s);
        UI.Pair(p, "风", data.S("wind_direction") + " " + data.S("wind_speed", "—") + "m/s", s);
        UI.Pair(p, "来源", data.S("source"), s);
        foreach (var day in data.Rows("forecast"))
            UI.Pair(p, day.S("date"), day.S("low") + "°—" + day.S("high") + "° · " + day.S("day") + " / " + day.S("night"), s);
        if (source.S("status") != "ok")
            p.Children.Add(UI.Caption("天气更新异常，保留上次结果。", s));
        _body.Children.Add(UI.Panel(p, s));
    }

    void Alerts(Skin s)
    {
        foreach (var alert in _app.Hub.Overview.Rows("alerts").Take(200))
        {
            var p = new StackPanel();
            p.Children.Add(UI.Text(alert.S("title"), s, 16, true));
            p.Children.Add(UI.Text(alert.S("detail"), s, 13));
            p.Children.Add(UI.Caption(Json.Updated(alert.N("created")) + " · " + (alert["resolved"] == null ? "未恢复" : "已恢复"), s));
            _body.Children.Add(UI.Panel(p, s));
        }

        if (_body.Children.Count == 0)
            Empty("暂无提醒记录。", s);
    }
}
