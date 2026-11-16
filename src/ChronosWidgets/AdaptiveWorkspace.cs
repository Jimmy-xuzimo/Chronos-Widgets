using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ChronosWidgets;
public sealed class AdaptiveWorkspace : IDisposable
{
    readonly App _app;
    readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly DispatcherTimer _probe = new() { Interval = TimeSpan.FromSeconds(15) };
    Task<IconSnapshot>? _reading;
    IconSnapshot _icons = new(false, Array.Empty<Rect>());
    readonly Dictionary<string, Window> _pagers = new();
    bool _disposed;
    readonly IDisposable _watcher;
    public IReadOnlyList<AdaptiveScreen> Screens { get; private set; } = Array.Empty<AdaptiveScreen>();
    public string Status => string.Join("；", Screens.Select(s => s.Status).Distinct());
    public AdaptiveWorkspace(App app)
    {
        _app = app;
        _watcher = DesktopObstacles.Watch(() => app.Dispatcher.InvokeAsync(() => {
            if (_disposed) return;
            _icons = new(false, Array.Empty<Rect>());
            foreach (var w in _app.Windows.Values) w.SetVisible(false);
            PagerVisibility(false);
            _debounce.Stop(); _debounce.Start();
        }));
        _debounce.Tick += async (_, _) => { _debounce.Stop(); if (!_icons.Known) await Detect(); Reflow(); };
        _probe.Tick += async (_, _) => await Detect();
        _probe.Start();
        _ = Detect();
    }
    public void Schedule() { if (_disposed) return; _debounce.Stop(); _debounce.Start(); }
    public void ScreenChanged()
    {
        Screens=Array.Empty<AdaptiveScreen>();
        foreach(var w in _app.Windows.Values) w.SetVisible(false);
        PagerVisibility(false); Schedule();
    }
    public async Task Detect()
    {
        if (_disposed || (_reading != null && !_reading.IsCompleted)) return;
        _reading = Task.Run(DesktopObstacles.Read);
        if (await Task.WhenAny(_reading, Task.Delay(1500)) == _reading)
        {
            var snapshot = await _reading;
            if (_disposed) return;
            bool changed = snapshot.Known != _icons.Known || !snapshot.Bounds.SequenceEqual(_icons.Bounds);
            _icons = snapshot;
            if (changed || Screens.Count == 0) Schedule();
        }
        else { _icons = new(false, Array.Empty<Rect>()); Schedule(); }
    }
    public ScreenLayout Setting(string id)
    {
        var found = _app.Settings.Screens.FirstOrDefault(s => s.Monitor == id);
        if (found != null) return found;
        return new() { Monitor = id };
    }
    public void ChangePage(string monitor, int delta)
    {
        var screen = Screens.FirstOrDefault(s => s.Display.Id == monitor);
        if (screen == null || screen.Pages < 2) return;
        var setting = _app.Settings.Screens.FirstOrDefault(s => s.Monitor == monitor);
        if (setting == null) { setting = new() { Monitor = monitor }; _app.Settings.Screens.Add(setting); }
        setting.Page = (Math.Clamp(setting.Page, 0, screen.Pages - 1) + delta + screen.Pages) % screen.Pages;
        _app.Save(); Reflow();
    }
    public bool IsOnPage(string widgetId)
    {
        foreach (var screen in Screens)
        {
            int page = Math.Clamp(Setting(screen.Display.Id).Page, 0, Math.Max(0, screen.Pages - 1));
            if (screen.Items.Any(p => p.Id == widgetId && p.Page == page)) return true;
        }
        return false;
    }
    public void Reflow()
    {
        if (_disposed || _app.Exiting) return;
        var displays = Display.All();
        if (displays.Count == 0) return;
        foreach (var pager in _pagers.Values) pager.Close(); _pagers.Clear();
        var screens = new List<AdaptiveScreen>();
        foreach (var display in displays)
        {
            var group = _app.Settings.Widgets.Where(w => (displays.FirstOrDefault(d => d.Id == w.Monitor) ?? displays[0]).Id == display.Id);
            var screen = AdaptiveLayout.Plan(display, group, Setting(display.Id), _icons.Bounds, _icons.Known);
            screens.Add(screen);
            foreach (var placement in screen.Items)
                if (_app.Windows.TryGetValue(placement.Id, out var window)) window.SetPlacement(placement, display);
        }
        Screens = screens;
        ClampManager(displays);
        foreach (var screen in screens.Where(s => s.Pages > 1)) CreatePager(screen);
        _app.RefreshVisibility();
        _app.Manager.RefreshStatus();
    }
    void ClampManager(System.Collections.Generic.IReadOnlyList<Display> displays)
    {
        var manager=_app.Manager;
        var handle=new WindowInteropHelper(manager).Handle;
        if(handle==IntPtr.Zero)return;
        Native.GetWindowRect(handle,out var r);
        var center=new Point((r.Left+r.Right)/2d,(r.Top+r.Bottom)/2d);
        var display=displays.FirstOrDefault(d=>d.Bounds.Contains(center))??displays[0];
        double width=Math.Max(180,display.Work.Width/display.Scale-20),height=Math.Max(160,display.Work.Height/display.Scale-20);
        manager.MinWidth=Math.Min(700,width);manager.MinHeight=Math.Min(480,height);
        manager.Width=Math.Min(manager.Width,width);manager.Height=Math.Min(manager.Height,height);
        Native.SetWindowPos(handle,IntPtr.Zero,(int)Math.Clamp(r.Left,display.Work.Left,Math.Max(display.Work.Left,display.Work.Right-manager.Width*display.Scale)),(int)Math.Clamp(r.Top,display.Work.Top,Math.Max(display.Work.Top,display.Work.Bottom-manager.Height*display.Scale)),(int)(manager.Width*display.Scale),(int)(manager.Height*display.Scale),0x0014);
    }
    void CreatePager(AdaptiveScreen screen)
    {
        var skin = _app.Skin;
        var row = new Grid();
        row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        int page = Math.Clamp(Setting(screen.Display.Id).Page, 0, screen.Pages - 1);
        var previous = UI.Button("‹", skin, () => ChangePage(screen.Display.Id, -1));
        var next = UI.Button("›", skin, () => ChangePage(screen.Display.Id, 1));
        previous.MinHeight = next.MinHeight = 32; previous.Margin = next.Margin = new(0); previous.Padding = next.Padding = new(0);
        previous.ToolTip = "上一页"; next.ToolTip = "下一页";
        var text = UI.Text($"{page+1} / {screen.Pages}", skin, 12); text.HorizontalAlignment = HorizontalAlignment.Center; text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(previous); row.Children.Add(text); Grid.SetColumn(text, 1); row.Children.Add(next); Grid.SetColumn(next, 2);
        var window = new Window { Title = "Chronos · 组件翻页", Content = new Border { Child = row, Background = skin.Card(10), CornerRadius = new(skin.Industrial ? 5 : 18), ClipToBounds = true }, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize, Width = screen.Pager.Width/screen.Display.Scale, Height = screen.Pager.Height/screen.Display.Scale };
        var attachment = new DesktopAttachment(window);
        window.SourceInitialized += (_, _) => attachment.Initialize();
        window.Loaded += (_, _) => { attachment.Apply(false, false); attachment.Place(new WidgetConfig { Monitor = screen.Display.Id, X=(screen.Pager.X-screen.Display.Work.X)/screen.Display.Scale,Y=(screen.Pager.Y-screen.Display.Work.Y)/screen.Display.Scale,Width=window.Width,Height=window.Height }); };
        window.Closed += (_, _) => attachment.Detach();
        _pagers[screen.Display.Id] = window; DesktopAttachment.Show(window, false);
    }
    public void PagerVisibility(bool visible) { foreach (var w in _pagers.Values) { if (visible) w.Show(); else w.Hide(); } }
    public void Dispose() { _disposed = true; _watcher.Dispose(); _debounce.Stop(); _probe.Stop(); foreach (var p in _pagers.Values) p.Close(); _pagers.Clear(); }
}
