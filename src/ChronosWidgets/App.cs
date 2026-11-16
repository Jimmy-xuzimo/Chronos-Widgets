using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace ChronosWidgets;
public sealed class App : System.Windows.Application
{
    public static App CurrentApp => (App)Current;
    public Storage Store { get; private set; } = null!;
    public AppSettings Settings { get; private set; } = new();
    public DataHub Hub { get; private set; } = null!;
    public ManagerWindow Manager { get; private set; } = null!;

    public new readonly Dictionary<string, WidgetWindow> Windows = new();
    readonly List<DetailsWindow> _details = new();
    Forms.NotifyIcon? _tray;
    Mutex? _mutex;
    CancellationTokenSource _stop = new();
    static System.Threading.Timer? _shutdownWatchdog;
    string _pipe = "";
    bool _hidden, _locked, _suspended, _exiting;
    WidgetConfig? _removed;
    List<WidgetConfig>? _arrangementUndo;
    public bool CanUndoArrangement => _arrangementUndo != null;
    public AdaptiveWorkspace? Workspace { get; private set; }
    public void RefreshVisibility() => Tick();

    DateTimeOffset _undoUntil;
    public bool Exiting => _exiting;
    public string HotkeyStatus { get; private set; } = "";
    public string Message { get; set; } = "";

    public event Action? ConfigurationChanged;
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new App
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };
        app.Startup += async (_, _) => await app.Start(args);
        app.DispatcherUnhandledException += (_, e) =>
        {
            try
            {
                if (app.Store != null)
                    File.AppendAllText(Path.Combine(app.Store.DirectoryPath, "error.log"), DateTimeOffset.Now.ToString("O") + " " + e.Exception.GetType().Name + Environment.NewLine);
            }
            catch
            {
            }

            e.Handled = true;
            MessageBox.Show("操作未完成，请打开管理器重试。若持续出现，请查看本机错误类型记录。", "Chronos Widgets", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        app.Run();
    }

    async Task Start(string[] args)
    {
        string? dir = null;
        int at = Array.IndexOf(args, "--data-dir");
        if (at >= 0 && at + 1 < args.Length)
            dir = Path.GetFullPath(args[at + 1]);
        _pipe = "ChronosWidgets-" + WindowsIdentity.GetCurrent().User!.Value.Replace('-', '_') + (dir == null ? "" : "-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(dir)))[..8]);
        if (args.Contains("--shutdown"))
        {
            var peers = InstanceLifecycle.SameExecutablePeers();
            await SendCommand("exit");
            bool exited = await InstanceLifecycle.WaitForExitAsync(peers, TimeSpan.FromSeconds(15));
            foreach (var peer in peers)
                peer.Dispose();
            Shutdown(exited ? 0 : 1);
            return;
        }

        if (args.Contains("--arrange"))
        {
            await SendCommand("arrange");
            Shutdown();
            return;
        }

        Store = new(dir);
        _mutex = new Mutex(true, @"Local\" + _pipe, out bool first);
        if (!first)
        {
            await SendCommand("show");
            Shutdown();
            return;
        }

        _ = Listen();
        Settings = Store.Load();
        if (Settings.FollowSystemAppearance)
            Settings.Dark = Storage.SystemDark();
        Hub = new(() => Settings);
        Hub.Changed += _ => Manager?.RefreshStatus();
        Hub.AuthenticationLost += () =>
        {
            Store.ClearSecret();
            foreach (var d in _details.ToArray())
                d.Close();
            Manager?.ShowConnection();
        };
        Hub.Clock += Tick;
        Manager = new(this);
        MainWindow = Manager;
        Manager.SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(Manager).Handle;
            var taskbar = Native.RegisterWindowMessage("TaskbarCreated");
            HwndSource.FromHwnd(handle)?.AddHook((IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (message == taskbar)
                    Dispatcher.InvokeAsync(() =>
                    {
                        RestoreWidgets();
                    });
                if (message == 0x312 && w.ToInt32() == 1)
                {
                    ShowManager();
                    handled = true;
                }

                return IntPtr.Zero;
            });
            HotkeyStatus = Native.RegisterHotKey(handle, 1, 0x4007, 0x57) ? "Ctrl + Alt + Shift + W 打开管理器" : "快捷键被占用，请使用托盘打开管理器";
        };
        SetupTray();
        Workspace = new(this);
        Manager.Show();
        if (args.Contains("--background"))
            Manager.Hide();
        foreach (var w in Settings.Widgets)
            CreateWindow(w);
        SystemEvents.SessionSwitch += OnSession;
        SystemEvents.PowerModeChanged += OnPower;
        SystemEvents.DisplaySettingsChanged += OnDisplays;
        SystemEvents.UserPreferenceChanged += OnPreference;
        if (args.Contains("--demo"))
        {
            await Hub.StartAsync(null, true);
            if (Settings.Widgets.Count == 0)
                Recommended();
            Manager.ShowWidgets();
        }
        else if (Store.ReadSecret()is LoginSecret saved)
        {
            try
            {
                var api = new ApiClient(saved.Origin);
                api.Persist = Store.SaveSecret;
                await api.RestoreAsync(saved);
                await Hub.StartAsync(api, false);
            }
            catch
            {
                Message = "自动登录未完成，请检查网络或重新登录";
                Manager.ShowConnection();
            }
        }

        Manager.RefreshStatus();
        if (args.Contains("--validate") && args.Contains("--demo") && dir != null)
            await Diagnostics.Run(this);
        if (args.Contains("--validate-adaptive") && args.Contains("--demo") && dir != null)
            await AdaptiveValidation.Run(this);
    }

    async Task SendCommand(string command)
    {
        try
        {
            using var p = new NamedPipeClientStream(".", _pipe, PipeDirection.Out, PipeOptions.Asynchronous);
            await p.ConnectAsync(1500);
            using var writer = new StreamWriter(p)
            {
                AutoFlush = true
            };
            await writer.WriteLineAsync(command);
        }
        catch
        {
        }
    }

    async Task Listen()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var p = new NamedPipeServerStream(_pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await p.WaitForConnectionAsync(_stop.Token);
                using var reader = new StreamReader(p);
                var buffer = new char[16];
                int n = await reader.ReadAsync(buffer.AsMemory(), _stop.Token);
                string command = new string (buffer, 0, n).Trim();
                _ = Dispatcher.InvokeAsync(() =>
                {
                    if (command == "exit")
                        ExitApp();
                    else if (command == "show")
                        ShowManager();
                    else if (command == "arrange")
                        ArrangeWidgets();
                });
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(500);
            }
        }
    }

    void SetupTray()
    {
        _tray = new Forms.NotifyIcon
        {
            Visible = true,
            Text = "Chronos Widgets",
            Icon = new System.Drawing.Icon(GetResourceStream(new Uri("pack://application:,,,/ChronosWidgets;component/Assets/app.ico")).Stream)
        };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开管理器", null, (_, _) => ShowManager());
        menu.Items.Add("显示／隐藏全部", null, (_, _) => ToggleVisibility());
        menu.Items.Add("解锁并恢复鼠标操作", null, (_, _) => UnlockAll());
        menu.Items.Add("一键自动排布", null, (_, _) => ArrangeWidgets());
        menu.Items.Add("组件上一页", null, (_, _) => { foreach (var s in Workspace?.Screens ?? Array.Empty<AdaptiveScreen>()) Workspace?.ChangePage(s.Display.Id, -1); });
        menu.Items.Add("组件下一页", null, (_, _) => { foreach (var s in Workspace?.Screens ?? Array.Empty<AdaptiveScreen>()) Workspace?.ChangePage(s.Display.Id, 1); });
        menu.Items.Add("重新检测桌面", null, async (_, _) => { if (Workspace != null) await Workspace.Detect(); });
        menu.Items.Add("锁定全部位置", null, (_, _) => LockAll());
        menu.Items.Add("退出", null, (_, _) => ExitApp());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowManager();
    }

    public Skin Skin => new(Settings.Theme, Settings.Dark);

    public void ShowManager()
    {
        Manager.Show();
        if (Manager.WindowState == WindowState.Minimized)
            Manager.WindowState = WindowState.Normal;
        Manager.Activate();
    }

    public void Save()
    {
        Store.Save(Settings);
        Workspace?.Schedule();
        ConfigurationChanged?.Invoke();
        Manager?.RefreshStatus();
    }

    public void ApplyAppearance()
    {
        Save();
        foreach (var w in Windows.Values)
            w.Apply();
        Manager.ApplyTheme();
        foreach (var d in _details)
            d.ApplyTheme();
    }

    public void Add(WidgetKind kind)
    {
        if (Settings.Widgets.Count >= 50)
        {
            Message = "最多添加 50 个组件";
            Manager.RefreshStatus();
            return;
        }

        var display = Display.All().First();
        var w = new WidgetConfig
        {
            Kind = kind,
            Monitor = display.Id
        };
        PlaceNew(w);
        Settings.Widgets.Add(w);
        CreateWindow(w);
        Save();
        Edit(w);
    }

    void PlaceNew(WidgetConfig w)
    {
        var display = Display.Resolve(w.Monitor);
        double height = display.Work.Height / display.Scale, width = display.Work.Width / display.Scale;
        w.X = Math.Max(12, width - w.Width - 24);
        w.Y = 24;
        for (int i = 0; i < 100; i++)
        {
            var rect = new Rect(w.X, w.Y, w.Width + 12, w.Height + 12);
            if (!Settings.Widgets.Any(v => v.Monitor == w.Monitor && rect.IntersectsWith(new Rect(v.X, v.Y, v.Width, v.Height))))
                break;
            w.Y += w.Height + 12;
            if (w.Y + w.Height > height - 12)
            {
                w.Y = 24;
                w.X = Math.Max(0, w.X - w.Width - 12);
            }
        }
    }

    void CreateWindow(WidgetConfig w)
    {
        var window = new WidgetWindow(this, w);
        Windows[w.Id] = window;
        DesktopAttachment.Show(window, w.Topmost);
        Workspace?.Schedule();
    }

    public void Recommended()
    {
        if (Settings.Widgets.Count > 0 && MessageBox.Show("用推荐布局替换当前组件？这只改变本机布局。", "Chronos Widgets", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;
        foreach (var window in Windows.Values)
            window.Destroy();
        Windows.Clear();
        Settings.Widgets.Clear();
        var types = new List<WidgetConfig>
        {
            new()
            {
                Kind = WidgetKind.NextClass
            }
        };
        types.AddRange(Hub.Overview.Rows("nodes").Take(3).Select(n => new WidgetConfig { Kind = WidgetKind.Device, Binding = n.S("id") }));
        types.Add(new() { Kind = WidgetKind.Website });
        types.Add(new() { Kind = WidgetKind.ClockWeather });
        var display = Display.All().First();
        foreach (var w in types)
        {
            w.Monitor = display.Id;
            PlaceNew(w);
            Settings.Widgets.Add(w);
            CreateWindow(w);
        }

        Save();
        Manager.ShowWidgets();
    }

    public void Remove(WidgetConfig w)
    {
        _removed = w.Copy();
        _undoUntil = DateTimeOffset.UtcNow.AddSeconds(10);
        Settings.Widgets.Remove(w);
        if (Windows.Remove(w.Id, out var window))
            window.Destroy();
        Save();
        Manager.ShowWidgets();
        Message = "已删除组件，十秒内可撤销";
        Manager.RefreshStatus();
    }

    public void Undo()
    {
        if (_removed == null || DateTimeOffset.UtcNow > _undoUntil)
        {
            Message = "没有可撤销的删除";
            Manager.RefreshStatus();
            return;
        }

        var w = _removed;
        _removed = null;
        Settings.Widgets.Add(w);
        CreateWindow(w);
        Save();
        Manager.ShowWidgets();
    }

    public void Edit(WidgetConfig w)
    {
        ShowManager();
        new WidgetEditor(this, w)
        {
            Owner = Manager
        }.ShowDialog();
        Manager.ShowWidgets();
    }

    public void UpdateWidget(WidgetConfig original, WidgetConfig next)
    {
        int index = Settings.Widgets.IndexOf(original);
        if (index < 0)
            return;
        if (Windows.Remove(original.Id, out var old))
            old.Destroy();
        Settings.Widgets[index] = next;
        CreateWindow(next);
        Save();
    }

    public void OpenDetails(WidgetConfig w)
    {
        if (!Hub.Connected)
        {
            ShowManager();
            Manager.ShowConnection();
            return;
        }

        var existing = _details.FirstOrDefault(d => d.WidgetId == w.Id);
        if (existing != null)
        {
            existing.Show();
            existing.Activate();
            return;
        }

        var details = new DetailsWindow(this, w);
        _details.Add(details);
        details.Closed += (_, _) => _details.Remove(details);
        details.Show();
    }

    public void ToggleVisibility()
    {
        _hidden = !_hidden;
        Tick();
        Manager.RefreshStatus();
    }

    public void LockAll()
    {
        foreach (var c in Settings.Widgets)
        {
            c.Locked = true;
            Windows[c.Id].Apply();
        }

        Save();
        Manager.ShowWidgets();
    }

    public void UnlockAll()
    {
        _hidden = false;
        foreach (var c in Settings.Widgets)
        {
            c.Locked = false;
            c.ClickThrough = false;
            Windows[c.Id].Apply(true);
        }

        Save();
        ShowManager();
        Manager.ShowWidgets();
    }

    void Tick()
    {
        if (_exiting)
            return;
        bool any = false;
        foreach (var w in Windows.Values.ToArray())
        {
            bool show = (Workspace?.IsOnPage(w.Config.Id) ?? false) && !_hidden && !_locked && !_suspended && !(w.Config.Topmost && Settings.AvoidFullscreen && Native.FullscreenOn(Display.Resolve(w.Config.Monitor)));
            if (!w.CanRestore)
            {
                if (show)
                    CreateWindow(w.Config);
                any |= show;
                continue;
            }

            w.SetVisible(show);
            if (show)
                w.MaintainDesktopLayer();
            any |= show;
        }

        Workspace?.PagerVisibility(!_hidden && !_locked && !_suspended);
        Hub.Paused = _locked || _suspended;
        Hub.ConsumersVisible = any || Manager.IsVisible || _details.Any(d => d.IsVisible);
    }

    void OnSession(object sender, SessionSwitchEventArgs e) => Dispatcher.InvokeAsync(() =>
    {
        _locked = e.Reason == SessionSwitchReason.SessionLock;
        Tick();
        if (!_locked)
            Hub.Refresh();
    });
    void OnPower(object sender, PowerModeChangedEventArgs e) => Dispatcher.InvokeAsync(() =>
    {
        if (e.Mode == PowerModes.Suspend)
            _suspended = true;
        else if (e.Mode == PowerModes.Resume)
            _suspended = false;
        Tick();
        if (e.Mode == PowerModes.Resume && !_locked) {
            Display.Invalidate(); Workspace?.Schedule();
            if (Workspace != null) _ = Workspace.Detect();
            Hub.Refresh();
        }
    });
    void OnDisplays(object? sender, EventArgs e) => Dispatcher.InvokeAsync(() =>
    {
        Display.Invalidate();
        Workspace?.ScreenChanged();
        Workspace?.Schedule();
        if (Workspace != null) _ = Workspace.Detect();
    });
    public void ArrangeWidgets()
    {
        _arrangementUndo = Settings.Widgets.Select(w => w.Copy()).ToList();
        foreach (var w in Settings.Widgets) { w.Width=320; w.Height=224; }
        Save(); Workspace?.Reflow();
        Message = "已恢复推荐尺寸与安全排布；可撤销";
        Manager.ShowWidgets();
    }

    public void UndoArrangement()
    {
        if (_arrangementUndo == null)
            return;
        var previous = _arrangementUndo;
        _arrangementUndo = null;
        ReplaceLayout(previous);
        Message = "已恢复自动排布之前的位置与尺寸";
        Manager.ShowWidgets();
    }

    void ReplaceLayout(IEnumerable<WidgetConfig> widgets)
    {
        foreach (var window in Windows.Values.ToArray())
            window.Destroy();
        Windows.Clear();
        Settings.Widgets = widgets.Select(w => w.Copy()).ToList();
        foreach (var widget in Settings.Widgets)
            CreateWindow(widget);
        Save();
        Tick();
    }

    void RestoreWidgets()
    {
        Workspace?.Schedule();
        if (Workspace != null) _ = Workspace.Detect();
        if (_exiting)
            return;
        foreach (var window in Windows.Values.ToArray())
            if (window.CanRestore)
                window.RestoreDesktop();
            else
                CreateWindow(window.Config);
        Manager.RefreshStatus();
        Tick();
    }

    void OnPreference(object sender, UserPreferenceChangedEventArgs e) => Dispatcher.InvokeAsync(() =>
    {
        Display.Invalidate(); Workspace?.Schedule();
        if (Workspace != null) _ = Workspace.Detect();
        if (!Settings.FollowSystemAppearance)
            return;
        bool dark = Storage.SystemDark();
        if (dark == Settings.Dark)
            return;
        Settings.Dark = dark;
        ApplyAppearance();
    });
    public async Task Connect(string server, string username, string password, bool remember)
    {
        foreach (var d in _details.ToArray())
            d.Close();
        Hub.Clear();
        Store.ClearSecret();
        var api = new ApiClient(server);
        if (remember)
            api.Persist = Store.SaveSecret;
        else
            Store.ClearSecret();
        try
        {
            await api.LoginAsync(username, password);
            await Hub.StartAsync(api, false);
            Message = "已连接自己的工作台";
        }
        catch
        {
            api.Dispose();
            throw;
        }

        Manager.ShowWidgets();
    }

    public async Task Demo()
    {
        foreach (var d in _details.ToArray())
            d.Close();
        await Hub.StartAsync(null, true);
        if (Settings.Widgets.Count == 0)
            Recommended();
        Manager.ShowWidgets();
    }

    public async Task Logout()
    {
        foreach (var d in _details.ToArray())
            d.Close();
        var client = Hub.Client;
        Store.ClearSecret();
        Hub.Clear(false);
        Manager.ShowConnection();
        if (client != null)
        {
            await client.LogoutAsync();
            client.Dispose();
        }
    }

    public void Import(AppSettings settings)
    {
        foreach (var w in Windows.Values)
            w.Destroy();
        Windows.Clear();
        Settings = settings;
        foreach (var c in Settings.Widgets)
            CreateWindow(c);
        Save();
        Manager.ApplyTheme();
        Manager.ShowWidgets();
    }

    public void ExitApp()
    {
        if (_exiting)
            return;
        _exiting = true;
        // A native desktop/COM teardown must never leave an explicitly closed app
        // holding runtime DLLs indefinitely. The watchdog only terminates this process.
        _shutdownWatchdog = new System.Threading.Timer(_ => Environment.Exit(0), null, 5000, Timeout.Infinite);
        try
        {
            Store.Save(Settings);
        }
        catch
        {
        }

        _stop.Cancel();
        SystemEvents.SessionSwitch -= OnSession;
        SystemEvents.PowerModeChanged -= OnPower;
        SystemEvents.DisplaySettingsChanged -= OnDisplays;
        SystemEvents.UserPreferenceChanged -= OnPreference;
        Workspace?.Dispose();
        Hub?.Dispose();
        foreach (var w in Windows.Values.ToArray())
            try
            {
                w.Destroy();
            }
            catch
            {
            }

        foreach (var d in _details.ToArray())
            try
            {
                d.Close();
            }
            catch
            {
            }

        if (Manager != null)
            Native.UnregisterHotKey(new WindowInteropHelper(Manager).Handle, 1);
        _tray?.Dispose();
        _mutex?.Dispose();
        Shutdown();
    }
}
