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
        Schedule();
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
    public bool IsOnPage(string widgetId)
    {
        foreach (var screen in Screens)
        {
            int page = 0;
            if (screen.Items.Any(p => p.Id == widgetId && p.Page == page)) return true;
        }
        return false;
    }
    public void Reflow()
    {
        if (_disposed || _app.Exiting) return;
        var displays = Display.All();
        if (displays.Count == 0) return;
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

    public void Dispose() { _disposed = true; _watcher.Dispose(); _debounce.Stop(); _probe.Stop(); }
}
