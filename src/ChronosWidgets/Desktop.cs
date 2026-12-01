using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace ChronosWidgets;
public sealed record Display(string Id, string Name, Rect Bounds, Rect Work, double Scale)
{
    static List<Display>? _cache;
    public static void Invalidate() => _cache = null;
    public static List<Display> All() => _cache ??= Read();
    static List<Display> Read()
    {
        var list = new List<Display>();
        foreach (var screen in Forms.Screen.AllScreens)
        {
            var d = new Native.DisplayDevice();
            d.cb = Marshal.SizeOf(d);
            string id = Native.EnumDisplayDevices(screen.DeviceName, 0, ref d, 1) ? d.DeviceID : screen.DeviceName;
            var r = screen.Bounds;
            var h = Native.MonitorFromPoint(new() { X = r.Left + 10, Y = r.Top + 10 }, 2);
            double scale = 1;
            try
            {
                if (Native.GetDpiForMonitor(h, 0, out uint x, out _) == 0)
                    scale = x / 96.0;
            }
            catch
            {
            }

            var w = screen.WorkingArea;
            list.Add(new(id, screen.DeviceName + (screen.Primary ? " · 主屏" : ""), new(r.Left, r.Top, r.Width, r.Height), new(w.Left, w.Top, w.Width, w.Height), Math.Clamp(scale, .75, 4)));
        }

        return list;
    }

    public static Display Resolve(string id) => All().FirstOrDefault(s => s.Id == id) ?? All().First();
    public Point ToScreen(double x, double y) => new(Work.X + x * Scale, Work.Y + y * Scale);
    public Point ToLocal(Point screen) => new((screen.X - Work.X) / Scale, (screen.Y - Work.Y) / Scale);
}

public sealed class DesktopAttachment
{
    // Keep WPF windows in this process and anchor their Z order to the icon
    // host. Explorer and wallpaper applications retain ownership of their layers.
    static readonly HashSet<IntPtr> WidgetHandles = new();
    static IntPtr _iconHost;
    readonly Window _window;
    IntPtr _hwnd;
    bool _topmost;

    public bool Attached { get; private set; }
    public bool Alive => _hwnd != IntPtr.Zero && Native.IsWindow(_hwnd);
    public string Status { get; private set; } = "等待桌面窗口";

    public DesktopAttachment(Window window) => _window = window;

    public void Initialize()
    {
        _hwnd = new WindowInteropHelper(_window).Handle;
        WidgetHandles.Add(_hwnd);
        _window.Closed += (_, _) => WidgetHandles.Remove(_hwnd);
        SetInputStyle(false);
    }

    void SetInputStyle(bool clickThrough)
    {
        const long toolWindow = 0x80, noActivate = 0x08000000, transparent = 0x20;
        long style = Native.GetWindowLongPtr(_hwnd, -20).ToInt64() | toolWindow | noActivate;
        Native.SetWindowLongPtr(_hwnd, -20, new IntPtr(clickThrough ? style | transparent : style & ~transparent));
    }

    public void Apply(bool topmost, bool through)
    {
        if (!Alive) return;
        _topmost = topmost;
        _window.Topmost = topmost;
        SetInputStyle(through);
        if (topmost)
        {
            WidgetHandles.Remove(_hwnd);
            Attached = false;
            Status = "始终置顶";
            return;
        }

        WidgetHandles.Add(_hwnd);
        MaintainDesktopLayer();
    }

    public static IntPtr FindDesktop()
    {
        if (Native.IsWindow(_iconHost) && Native.FindWindowEx(_iconHost, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            return _iconHost;

        _iconHost = IntPtr.Zero;
        var shell = Native.GetShellWindow();
        if (shell == IntPtr.Zero) return IntPtr.Zero;
        Native.GetWindowThreadProcessId(shell, out var explorer);
        Native.EnumWindows((window, _) =>
        {
            Native.GetWindowThreadProcessId(window, out var process);
            if (process != explorer || Native.FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
                return true;
            _iconHost = window;
            return false;
        }, IntPtr.Zero);
        return _iconHost;
    }

    public static void Show(Window window, bool topmost) => window.Show();

    public void Detach() => WidgetHandles.Remove(_hwnd);

    public void Place(WidgetConfig config)
    {
        if (!Alive) return;
        var display = Display.Resolve(config.Monitor);
        double width = Math.Min(config.Width, display.Work.Width / display.Scale);
        double height = Math.Min(config.Height, display.Work.Height / display.Scale);
        var point = display.ToScreen(
            Math.Clamp(config.X, 0, display.Work.Width / display.Scale - width),
            Math.Clamp(config.Y, 0, display.Work.Height / display.Scale - height));
        int x = (int)Math.Round(point.X), y = (int)Math.Round(point.Y);
        int w = (int)Math.Round(width * display.Scale), h = (int)Math.Round(height * display.Scale);
        if (Native.GetWindowRect(_hwnd, out var current) && current.Left == x &&
            current.Top == y && current.Right == x + w && current.Bottom == y + h)
            return;
        Native.SetWindowPos(_hwnd, IntPtr.Zero, x, y, w, h, 0x0014);
    }

    public void MaintainDesktopLayer()
    {
        if (_topmost || !Alive || !_window.IsVisible) return;
        const uint previous = 3;
        const uint orderOnly = 0x0013 | 0x0200;
        var host = FindDesktop();
        if (host == IntPtr.Zero)
        {
            if (Attached || Status == "等待桌面窗口")
                Native.SetWindowPos(_hwnd, new IntPtr(1), 0, 0, 0, 0, orderOnly);
            Attached = false;
            Status = "等待 Windows 桌面恢复";
            return;
        }

        var anchor = Native.GetWindow(host, previous);
        while (anchor != IntPtr.Zero && WidgetHandles.Contains(anchor))
        {
            if (anchor == _hwnd)
            {
                Attached = true;
                Status = "桌面层 · 已固定";
                return;
            }
            anchor = Native.GetWindow(anchor, previous);
        }

        // Inserting after a topmost anchor would promote this window to the
        // topmost band. HWND_TOP here means top of the ordinary band instead.
        if (anchor != IntPtr.Zero && (Native.GetWindowLongPtr(anchor, -20).ToInt64() & 8) != 0)
            anchor = IntPtr.Zero;
        Attached = Native.SetWindowPos(_hwnd, anchor, 0, 0, 0, 0, orderOnly);
        Status = Attached ? "桌面层 · 已固定" : "正在恢复桌面层";
    }

    public static Point Cursor()
    {
        Native.GetCursorPos(out var p);
        return new(p.X, p.Y);
    }
}

public static class Native
{
    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lparam);
    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RectI
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DisplayDevice
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string cls, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? name);
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr param);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")]
    public static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(IntPtr hwnd, IntPtr insert, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")]
    public static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")]
    public static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern bool AreDpiAwarenessContextsEqual(IntPtr one, IntPtr two);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool EnumDisplayDevices(string name, uint index, ref DisplayDevice device, uint flags);
    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hwnd, out RectI rect);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    public static bool FullscreenOn(Display display)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero)
            return false;
        GetWindowThreadProcessId(h, out var pid);
        if (pid == Environment.ProcessId)
            return false;
        var cls = new StringBuilder(256);
        GetClassName(h, cls, 256);
        if (cls.ToString()is "WorkerW" or "Progman")
            return false;
        if (!GetWindowRect(h, out var r))
            return false;
        return r.Left <= display.Bounds.Left && r.Top <= display.Bounds.Top && r.Right >= display.Bounds.Right && r.Bottom >= display.Bounds.Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
}
