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
    readonly Window _window;
    IntPtr _hwnd;
    long _style;
    IntPtr _parent;
    IntPtr _desktopOwner, _originalOwner;
    long _originalEx;
    public bool Attached { get; private set; }
    public bool Alive => _hwnd != IntPtr.Zero && Native.IsWindow(_hwnd);
    public string Status { get; private set; } = "等待桌面窗口";

    public DesktopAttachment(Window window)
    {
        _window = window;
    }

    public void Initialize()
    {
        _hwnd = new WindowInteropHelper(_window).Handle;
        _style = Native.GetWindowLongPtr(_hwnd, -16).ToInt64();
        _originalOwner = Native.GetWindow(_hwnd, 4);
        _originalEx = Native.GetWindowLongPtr(_hwnd, -20).ToInt64();
        Native.SetWindowLongPtr(_hwnd, -20, new IntPtr(Native.GetWindowLongPtr(_hwnd, -20).ToInt64() | 0x80));
    }

    public void Apply(bool topmost, bool through)
    {
        if (_hwnd == IntPtr.Zero)
            Initialize();
        Detach();
        if (topmost)
        {
            _window.Topmost = true;
            Status = "始终置顶";
        }
        else
        {
            _window.Topmost = false;
            var worker = FindDesktop();
            if (worker == Native.FindWindow("Progman", null) && worker != IntPtr.Zero)
            {
                // Keep WPF layered windows top-level: newer Explorer compositors may
                // accept SetParent yet never composite a transparent child window.
                Native.SetWindowLongPtr(_hwnd, -8, worker);
                if (Native.GetWindow(_hwnd, 4) == worker)
                {
                    _desktopOwner = worker;
                    Status = "桌面伴随模式 · 兼容渲染";
                }
                else
                    Status = "桌面关联失败 · 普通浮窗";
            }
            else if (worker != IntPtr.Zero && Native.IsWindow(worker))
            {
                var childDpi = Native.GetWindowDpiAwarenessContext(_hwnd);
                var parentDpi = Native.GetWindowDpiAwarenessContext(worker);
                if (!Native.AreDpiAwarenessContextsEqual(childDpi, parentDpi))
                {
                    Status = "桌面层缩放不兼容 · 普通浮窗";
                }
                else
                {
                    Native.SetWindowLongPtr(_hwnd, -16, new IntPtr((_style & ~0x80000000L) | 0x40000000L));
                    Marshal.SetLastPInvokeError(0);
                    Native.SetParent(_hwnd, worker);
                    if (Native.GetParent(_hwnd) == worker)
                    {
                        _parent = worker;
                        Attached = true;
                        Status = "已贴在桌面";
                    }
                    else
                    {
                        Native.SetWindowLongPtr(_hwnd, -16, new IntPtr(_style));
                        Status = "桌面挂载失败 · 普通浮窗";
                    }
                }
            }
            else
                Status = "未找到桌面层 · 普通浮窗";
        }

        long ex = Native.GetWindowLongPtr(_hwnd, -20).ToInt64();
        if (_desktopOwner != IntPtr.Zero)
            ex |= 0x08000000L;
        Native.SetWindowLongPtr(_hwnd, -20, new IntPtr(through ? ex | 0x20 : ex & ~0x20));
    }

    public static IntPtr FindDesktop()
    {
        var progman = Native.FindWindow("Progman", null);
        IntPtr worker = IntPtr.Zero;
        if (progman == IntPtr.Zero)
            return worker;
        Native.SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 2, 1000, out _);
        Native.EnumWindows((top, _) =>
        {
            if (Native.FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                worker = Native.FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return true;
        }, IntPtr.Zero);
        if (worker == IntPtr.Zero && Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            worker = progman;
        return worker;
    }

    public static void Show(Window window, bool topmost)
    {
        var parent = topmost ? IntPtr.Zero : FindDesktop();
        if (parent == Native.FindWindow("Progman", null))
            parent = IntPtr.Zero;
        var old = parent == IntPtr.Zero ? IntPtr.Zero : Native.SetThreadDpiAwarenessContext(Native.GetWindowDpiAwarenessContext(parent));
        try
        {
            window.Show();
        }
        finally
        {
            if (old != IntPtr.Zero)
                Native.SetThreadDpiAwarenessContext(old);
        }
    }

    public void Detach()
    {
        if (_hwnd == IntPtr.Zero)
            return;
        if (Attached)
        {
            Native.SetParent(_hwnd, IntPtr.Zero);
            Native.SetWindowLongPtr(_hwnd, -16, new IntPtr(_style));
        }

        if (_desktopOwner != IntPtr.Zero)
        {
            Native.SetWindowLongPtr(_hwnd, -8, _originalOwner);
            long ex = Native.GetWindowLongPtr(_hwnd, -20).ToInt64();
            Native.SetWindowLongPtr(_hwnd, -20, new IntPtr((ex & ~0x08000000L) | (_originalEx & 0x08000000L)));
            _desktopOwner = IntPtr.Zero;
        }

        _parent = IntPtr.Zero;
        Attached = false;
    }

    public void Place(WidgetConfig config)
    {
        var display = Display.Resolve(config.Monitor);
        double width = Math.Min(config.Width, display.Work.Width / display.Scale), height = Math.Min(config.Height, display.Work.Height / display.Scale);
        double x = Math.Clamp(config.X, 0, Math.Max(0, display.Work.Width / display.Scale - width)), y = Math.Clamp(config.Y, 0, Math.Max(0, display.Work.Height / display.Scale - height));
        var p = display.ToScreen(x, y);
        var point = new Native.Point
        {
            X = (int)Math.Round(p.X),
            Y = (int)Math.Round(p.Y)
        };
        if (Attached && Native.IsWindow(_parent))
            Native.ScreenToClient(_parent, ref point);
        else if (Attached)
        {
            Attached = false;
            Status = "桌面窗口已变化，等待恢复";
        }

        Native.SetWindowPos(_hwnd, _window.Topmost ? new IntPtr(-1) : IntPtr.Zero, point.X, point.Y, (int)Math.Round(width * display.Scale), (int)Math.Round(height * display.Scale), 0x0010 | 0x0004);
        MaintainDesktopLayer();
    }

    public void MaintainDesktopLayer()
    {
        if (_desktopOwner == IntPtr.Zero || !Native.IsWindow(_desktopOwner) || !Native.IsWindow(_hwnd))
            return;
        var after = Native.GetWindow(_desktopOwner, 3);
        while (after != IntPtr.Zero)
        {
            if (after == _hwnd)
                return; // Already in the contiguous desktop-widget group.
            if (Native.GetWindow(after, 4) != _desktopOwner)
                break;
            after = Native.GetWindow(after, 3);
        }

        if (after == IntPtr.Zero)
            after = new IntPtr(-2);
        Native.SetWindowPos(_hwnd, after, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200 | 0x0400);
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
