using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ChronosWidgets;
public sealed class ManagerWindow : Window
{
    static Version CurrentVersion => typeof(App).Assembly.GetName().Version ?? new(1, 3, 1);
    readonly App _app;
    readonly Grid _shell = new();
    readonly StackPanel _nav = new();
    readonly Border _rail = new();
    readonly ScrollViewer _pageScroll = new();
    readonly StackPanel _page = new();
    readonly TextBlock _status = new();
    readonly TextBlock _notice = new();
    string _section = "组件";
    bool _busy;
    public ManagerWindow(App app)
    {
        _app = app;
        Title = "Chronos Widgets · 桌面工作空间";
        Width = 1000;
        Height = 740;
        MinWidth = 700;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = DesktopDesign.Font;
        UseLayoutRounding = true;
        _shell.ColumnDefinitions.Add(new() { Width = new GridLength(192) });
        _shell.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        Content = _shell;
        UI.StyleWindow(this);
        _rail.Margin = new(14, 14, 0, 14);
        _rail.Padding = new(12, 14, 12, 12);
        _rail.BorderThickness = new(1);
        _rail.Child = UI.Scroll(_nav, _app.Skin);
        _shell.Children.Add(_rail);
        var right = new DockPanel
        {
            Margin = new(20, 20, 24, 16)
        };
        Grid.SetColumn(right, 1);
        _shell.Children.Add(right);
        var footer = new StackPanel
        {
            Margin = new(0, 8, 0, 0)
        };
        _status.FontSize = 11;
        _status.TextWrapping = TextWrapping.Wrap;
        _notice.FontSize = 11;
        _notice.TextWrapping = TextWrapping.Wrap;
        footer.Children.Add(_notice);
        footer.Children.Add(_status);
        DockPanel.SetDock(footer, Dock.Bottom);
        right.Children.Add(footer);
        _pageScroll.Content = _page;
        _pageScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _pageScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        right.Children.Add(_pageScroll);
        _app.ConfigurationChanged += () =>
        {
            if (_section == "组件")
                Render();
        };
        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Height = Math.Min(Height, area.Height - 30);
            ApplyTheme();
        };
        Closing += CloseManager;
        Render();
    }

    void CloseManager(object? sender, CancelEventArgs e)
    {
        if (!_app.Exiting)
        {
            e.Cancel = true;
            Hide();
        }
    }

    public void RefreshStatus()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.InvokeAsync(RefreshStatus);
            return;
        }

        _status.Text = (_app.Hub == null ? "正在启动" : _app.Hub.Status) + "  ·  " + _app.Settings.Widgets.Count + " 个组件 · " + (_app.Workspace?.Status ?? "检测屏幕中");
        _notice.Text = _app.Message;
        _status.Foreground = _app.Skin.Muted;
        _notice.Foreground = _app.Skin.Accent;
    }

    public void ShowWidgets()
    {
        _section = "组件";
        Render();
    }

    public void ShowConnection()
    {
        _section = "连接";
        Render();
        Show();
        Activate();
    }

    public void ApplyTheme()
    {
        Background = _app.Skin.Backdrop;
        Render();
        UI.UpdateTitleBar(this, _app.Settings.Dark);
    }

    void Render()
    {
        var s = _app.Skin;
        Background = s.Backdrop;
        _rail.Background = s.Surface;
        _rail.BorderBrush = s.Line;
        _rail.CornerRadius = new(s.Radius);
        _nav.Children.Clear();
        var logo = new StackPanel
        {
            Margin = new(2, 0, 0, 26)
        };
        logo.Children.Add(new Border { Child = UI.Icon("widgets", s, 23), Background = s.Tint, CornerRadius = new(s.ControlRadius), Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Left, Margin = new(0, 0, 0, 10) });
        logo.Children.Add(UI.Text("Chronos", s, 23, true));
        logo.Children.Add(UI.Caption("桌面工作空间", s));
        _nav.Children.Add(logo);
        foreach (var title in new[]
        {
            "组件",
            "外观",
            "连接",
            "关于"
        }

        )
        {
            var name = title;
            var button = UI.Button(name, s, () =>
            {
                _section = name;
                _pageScroll.ScrollToTop();
                Render();
            }, name == _section);
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Margin = new(0, 0, 0, 7);
            _nav.Children.Add(button);
        }

        _nav.Children.Add(UI.Caption("托盘持续运行\n关闭此窗口不会退出", s));
        _page.Children.Clear();
        var heading = UI.Text(_section == "组件" ? "桌面组件" : _section, s, 30, true);
        heading.Margin = new(0, 0, 0, 8);
        _page.Children.Add(heading);
        switch (_section)
        {
            case "组件":
                Widgets(s);
                break;
            case "外观":
                Appearance(s);
                break;
            case "连接":
                Connection(s);
                break;
            default:
                About(s);
                break;
        }

        RefreshStatus();
    }

    void Widgets(Skin s)
    {
        _page.Children.Add(UI.Caption("固定在桌面，可滚动浏览列表。", s));
        var commands = new WrapPanel
        {
            Margin = new(0, 18, 0, 12)
        };
        commands.Children.Add(UI.Button("＋ 添加组件", s, () => AddMenu(s), true));
        var arrange = UI.Button("一键排布", s, _app.ArrangeWidgets);
        arrange.ToolTip = "按每屏右侧 30% 安全排布；自动避让图标，空间不足时紧凑缩放";
        commands.Children.Add(arrange);
        commands.Children.Add(UI.Button("屏幕布局", s, () => new LayoutPreviewWindow(_app) { Owner = this }.Show()));
        var undoLayout = UI.Button("撤销排布", s, _app.UndoArrangement);
        undoLayout.IsEnabled = _app.CanUndoArrangement;
        commands.Children.Add(undoLayout);
        commands.Children.Add(UI.Button("重置为推荐布局", s, _app.Recommended));
        commands.Children.Add(UI.Button("显示／隐藏", s, _app.ToggleVisibility));
        commands.Children.Add(UI.Button("锁定全部", s, _app.LockAll));
        commands.Children.Add(UI.Button("恢复操作", s, _app.UnlockAll));
        commands.Children.Add(UI.Button("撤销删除", s, _app.Undo));
        _page.Children.Add(commands);
        if (_app.Settings.Widgets.Count == 0)
        {
            var empty = new StackPanel
            {
                Margin = new(8, 20, 8, 20)
            };
            empty.Children.Add(UI.Text("从第一个组件开始", s, 20, true));
            empty.Children.Add(UI.Text("连接工作台后可选择自己的云服务器、NAS 和电脑。也可以先用离线演示看看效果。", s, 13, false, true));
            empty.Children.Add(UI.Button("体验虚构演示", s, async () => await _app.Demo()));
            _page.Children.Add(UI.Panel(empty, s, 24));
        }

        foreach (var w in _app.Settings.Widgets.ToArray())
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var info = new StackPanel();
            info.Children.Add(UI.Text(WidgetRenderer.Title(w, _app.Hub), s, 15, true));
            string status = (w.Locked ? "已锁定" : "可移动") + " · " + (w.Topmost ? "置顶" : "贴桌面") + (w.ClickThrough ? " · 鼠标穿透" : "") + " · " + (int)w.Width + " × " + (int)w.Height;
            info.Children.Add(UI.Caption(status, s));
            if (_app.Windows.TryGetValue(w.Id, out var window))
                info.Children.Add(UI.Caption(window.DesktopStatus, s));
            var item = new DockPanel();
            var icon = new Border { Width = 34, Height = 34, CornerRadius = new(s.ControlRadius), Background = s.Tint, Child = UI.Icon(UI.IconFor(w.Kind), s, 17), Margin = new(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top };
            DockPanel.SetDock(icon, Dock.Left);
            item.Children.Add(icon);
            item.Children.Add(info);
            grid.Children.Add(item);
            var actions = new WrapPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };
            actions.Children.Add(UI.Button("详情", s, () => _app.OpenDetails(w)));
            actions.Children.Add(UI.Button("设置", s, () => _app.Edit(w)));
            actions.Children.Add(UI.Button("↑", s, () => MoveOrder(w,-1)));
            actions.Children.Add(UI.Button("↓", s, () => MoveOrder(w,1)));
            actions.Children.Add(UI.Button("删除", s, () => _app.Remove(w)));
            Grid.SetColumn(actions, 1);
            grid.Children.Add(actions);
            _page.Children.Add(UI.Panel(grid, s, 14));
        }

        var files = new WrapPanel
        {
            Margin = new(0, 12, 0, 0)
        };
        files.Children.Add(UI.Button("导出安全布局", s, Export));
        files.Children.Add(UI.Button("导入布局", s, Import));
        _page.Children.Add(files);
        _page.Children.Add(UI.Caption("导出仅包含组件与外观布局；设备／网站绑定和账号信息不会导出。", s));
    }

    void MoveOrder(WidgetConfig w, int delta)
    {
        int i=_app.Settings.Widgets.IndexOf(w), next=Math.Clamp(i+delta,0,_app.Settings.Widgets.Count-1);
        _app.Settings.Widgets.RemoveAt(i);_app.Settings.Widgets.Insert(next,w);_app.Save();Render();
    }

    void AddMenu(Skin s)
    {
        var menu = Menus.Create(s);
        foreach (var kind in Enum.GetValues<WidgetKind>())
        {
            var k = kind;
            var item = new MenuItem
            {
                Header = WidgetConfig.Name(k),
                Foreground = s.Ink,
                Padding = new(10, 7, 10, 7)
            };
            item.Click += (_, _) => _app.Add(k);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    void Appearance(Skin s)
    {
        _page.Children.Add(UI.Text("配色同时应用于桌面组件与管理器。", s, 13, false, true));
        var modes = new WrapPanel
        {
            Margin = new(0, 12, 0, 8)
        };
        void Mode(string name, bool? dark) => modes.Children.Add(UI.Button(name, s, () =>
        {
            _app.Settings.FollowSystemAppearance = dark == null;
            _app.Settings.Dark = dark ?? Storage.SystemDark();
            _app.ApplyAppearance();
        }, dark == null ? _app.Settings.FollowSystemAppearance : !_app.Settings.FollowSystemAppearance && _app.Settings.Dark == dark));
        Mode("浅色", false);
        Mode("深色", true);
        Mode("跟随 Windows", null);
        _page.Children.Add(modes);
        UI.Section(_page, "适配壁纸", s);
        var wallpapers = new WrapPanel();
        void Wallpaper(string name, bool? dark, double transparency) => wallpapers.Children.Add(UI.Button(name, s, () =>
        {
            if (dark.HasValue)
            {
                _app.Settings.FollowSystemAppearance = false;
                _app.Settings.Dark = dark.Value;
            }

            _app.Settings.Transparency = transparency;
            _app.ApplyAppearance();
        }));
        Wallpaper("明亮壁纸", false, 20);
        Wallpaper("深暗壁纸", true, 25);
        Wallpaper("复杂壁纸 · 提高可读性", null, 10);
        _page.Children.Add(wallpapers);
        _page.Children.Add(UI.Caption("按壁纸选择文字明暗和背景透明度，也可在组件设置中单独覆盖。", s));
        UI.Section(_page, "配色", s);
        var themes = new WrapPanel
        {
            Margin = new(0, 12, 0, 16)
        };
        foreach (var palette in Themes.All)
        {
            var p = palette;
            var b = UI.Button("", s, () =>
            {
                _app.Settings.Theme = p.Id;
                _app.ApplyAppearance();
            });
            b.Width = 145;
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };
            row.Children.Add(new Border { Width = 21, Height = 21, CornerRadius = new(p.Id == "industrial" ? 3 : 12), Background = UI.Brush(p.G1), Margin = new(0, 0, 9, 0) });
            row.Children.Add(UI.Text(p.Name + (_app.Settings.Theme == p.Id ? " ✓" : ""), s, 12));
            b.Content = row;
            themes.Children.Add(b);
        }

        _page.Children.Add(themes);
        UI.Section(_page, "背景透光强度", s);
        var label = UI.Text(((int)_app.Settings.Transparency) + "%", s, 20, true);
        _page.Children.Add(label);
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = _app.Settings.Transparency,
            TickFrequency = 5,
            IsSnapToTickEnabled = true,
            Margin = new(0, 8, 0, 18)
        };
        slider.ValueChanged += (_, _) =>
        {
            _app.Settings.Transparency = slider.Value;
            label.Text = ((int)slider.Value) + "%";
            _app.Store.Save(_app.Settings);
            foreach (var w in _app.Windows.Values)
                w.Apply();
        };
        _page.Children.Add(slider);
        _page.Children.Add(UI.Check("自动吸附：屏幕边缘、相邻组件与 12 DIP 网格", _app.Settings.Snap, s, v =>
        {
            _app.Settings.Snap = v;
            _app.Save();
        }));
        _page.Children.Add(UI.Check("省电模式：降低刷新频率和阴影开销", _app.Settings.PowerSaving, s, v =>
        {
            _app.Settings.PowerSaving = v;
            _app.ApplyAppearance();
        }));
        _page.Children.Add(UI.Check("置顶组件自动避让全屏应用", _app.Settings.AvoidFullscreen, s, v =>
        {
            _app.Settings.AvoidFullscreen = v;
            _app.Save();
        }));
        _page.Children.Add(UI.Check("登录 Windows 后自动启动", Storage.StartupEnabled, s, v =>
        {
            try
            {
                Storage.StartupEnabled = v;
            }
            catch
            {
                _app.Message = "无法设置自启动，请检查当前用户权限";
                RefreshStatus();
            }
        }));
        UI.Section(_page, "桌面操作", s);
        _page.Children.Add(UI.Text("拖动标题移动，靠近边缘或相邻组件会自动吸附，按住 Shift 可临时关闭。组件页的一键排布支持撤销，并保留已锁定组件。右下角缩放；右键可设置透明度、明暗和层级。", s, 13, false, true));
        _page.Children.Add(UI.Caption(_app.HotkeyStatus, s));
    }

    void Connection(Skin s)
    {
        _page.Children.Add(UI.Text("连接自己部署的 Chronos 工作台。业务数据保存在服务器。", s, 13, false, true));
        var secret = _app.Store.ReadSecret();
        var server = new TextBox
        {
            Text = _app.Hub.Client?.Origin ?? secret?.Origin ?? "",
            MinHeight = 38,
            FontSize = 14,
            Padding = new(10),
            Margin = new(0, 4, 0, 14),
            Background = s.Surface,
            Foreground = s.Ink,
            BorderBrush = s.Line
        };
        var user = new TextBox
        {
            Text = _app.Hub.Client?.Username ?? secret?.Username ?? "",
            MinHeight = 38,
            FontSize = 14,
            Padding = new(10),
            Margin = new(0, 4, 0, 14),
            Background = s.Surface,
            Foreground = s.Ink,
            BorderBrush = s.Line
        };
        var pass = new PasswordBox
        {
            MinHeight = 38,
            FontSize = 14,
            Padding = new(10),
            Margin = new(0, 4, 0, 14),
            Background = s.Surface,
            Foreground = s.Ink,
            BorderBrush = s.Line
        };
        _page.Children.Add(UI.Caption("HTTPS 工作台根地址，例如 https://panel.example.com", s));
        _page.Children.Add(server);
        _page.Children.Add(UI.Caption("账号", s));
        _page.Children.Add(user);
        _page.Children.Add(UI.Caption("密码", s));
        _page.Children.Add(pass);
        bool remember = true;
        _page.Children.Add(UI.Check("加密保存登录信息，下次自动登录", true, s, v => remember = v));
        var result = UI.Text("", s, 12, false, true);
        var row = new WrapPanel();
        var login = UI.Button("连接工作台", s, async () =>
        {
            if (_busy)
                return;
            if (server.Text.Trim() == "" || user.Text.Trim() == "" || pass.Password == "")
            {
                result.Text = "请填写服务器、账号和密码";
                return;
            }

            _busy = true;
            result.Text = "正在连接…";
            try
            {
                await _app.Connect(server.Text, user.Text.Trim(), pass.Password, remember);
                pass.Clear();
            }
            catch (Exception e)
            {
                result.Text = e is ArgumentException || e is ApiException ? e.Message : "连接失败，请检查网络和服务端";
            }
            finally
            {
                _busy = false;
            }
        }, true);
        row.Children.Add(login);
        row.Children.Add(UI.Button("体验虚构演示", s, async () => await _app.Demo()));
        row.Children.Add(UI.Button("退出登录", s, async () => await _app.Logout()));
        _page.Children.Add(row);
        _page.Children.Add(result);
        _page.Children.Add(UI.Caption("凭据由 Windows 当前用户加密；退出会清除。连接使用 HTTPS，不跳过证书验证。演示不连接真实设备。", s));
    }

    void About(Skin s)
    {
        _page.Children.Add(UI.Text("Chronos Widgets " + CurrentVersion.ToString(3), s, 20, true));
        _page.Children.Add(UI.Text("把课表、设备与日常信息放在桌面。Windows 11 x64 · Apache 2.0。", s, 13, false, true));
        UI.Section(_page, "使用与维护", s);
        _page.Children.Add(UI.Text("桌面程序读取现有 API，电脑与 NAS 的上报仍由原有采集器完成。账号、订阅、服务和资讯源在工作台网页维护。", s, 13));
        var row = new WrapPanel();
        row.Children.Add(UI.Button("GitHub 项目", s, () => UI.Open("https://github.com/Jimmy-xuzimo/Chronos-Widgets")));
        row.Children.Add(UI.Button("检查更新", s, async () => await CheckUpdates()));
        row.Children.Add(UI.Button("打开工作台", s, () => UI.Open(_app.Hub.Client?.Origin)));
        row.Children.Add(UI.Button("立即刷新", s, _app.Hub.Refresh));
        _page.Children.Add(row);
        UI.Section(_page, "当前状态", s);
        UI.Pair(_page, "登录", _app.Hub.Demo ? "离线虚构演示" : _app.Hub.Client?.Username ?? "未登录", s);
        UI.Pair(_page, "布局目录", _app.Store.DirectoryPath, s);
        UI.Pair(_page, "显示器", Display.All().Count.ToString(), s);
        UI.Pair(_page, "快捷键", _app.HotkeyStatus, s);
        _page.Children.Add(UI.Caption("桌面层状态可在组件列表查看。资源管理器恢复后会自动重新定位。", s));
    }

    async Task CheckUpdates()
    {
        try
        {
            using var client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(12)
            };
            client.DefaultRequestHeaders.Add("User-Agent", "ChronosWidgets/1.0");
            var json = JsonNode.Parse(await client.GetStringAsync("https://api.github.com/repos/Jimmy-xuzimo/Chronos-Widgets/releases/latest")) as JsonObject;
            string tag = json.S("tag_name");
            if (Version.TryParse(tag.TrimStart('v'), out var version) && new Version(version.Major, version.Minor, Math.Max(0, version.Build), 0) > CurrentVersion)
            {
                if (MessageBox.Show("发现 " + tag + "，打开官方下载页？", "Chronos Widgets", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    UI.Open(json.S("html_url"));
            }
            else
                MessageBox.Show("当前已是最新发行版。", "Chronos Widgets");
        }
        catch
        {
            MessageBox.Show("暂时无法检查更新，可从 GitHub 发布页查看。", "Chronos Widgets");
        }
    }

    void Export()
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Filter = "布局文件 (*.json)|*.json",
                FileName = "chronos-layout.json"
            };
            if (dialog.ShowDialog() == true)
                File.WriteAllText(dialog.FileName, Storage.Export(_app.Settings));
        }
        catch
        {
            MessageBox.Show("布局导出失败，请检查目标位置权限。", "Chronos Widgets");
        }
    }

    void Import()
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Filter = "布局文件 (*.json)|*.json"
            };
            if (dialog.ShowDialog() != true)
                return;
            if (new FileInfo(dialog.FileName).Length > 1024 * 1024)
                throw new FormatException("布局文件过大");
            var config = Storage.Import(File.ReadAllText(dialog.FileName));
            if (MessageBox.Show("替换本机布局？导入后请重新选择设备与网站。", "Chronos Widgets", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                _app.Import(config);
        }
        catch
        {
            MessageBox.Show("无法导入：布局格式、版本或内容无效。", "Chronos Widgets");
        }
    }
}
