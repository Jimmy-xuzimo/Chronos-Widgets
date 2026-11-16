using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace ChronosWidgets;
public sealed record IconSnapshot(bool Known, IReadOnlyList<Rect> Bounds);
public static class DesktopObstacles
{
    static IntPtr ListHandle;
    delegate void WinEvent(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    public static IDisposable Watch(Action changed) => new Watcher(changed);
    sealed class Watcher : IDisposable
    {
        readonly WinEvent _callback;
        readonly IntPtr _hook;
        public Watcher(Action changed)
        {
            _callback = (_,evt,window,_,_,_,_) => { if ((evt <= 0x8004 || evt == 0x800B) && window != IntPtr.Zero && window == ListHandle) changed(); };
            _hook = SetWinEventHook(0x8000, 0x800B, IntPtr.Zero, _callback, 0, 0, 2);
        }
        public void Dispose() { if (_hook != IntPtr.Zero) UnhookWinEvent(_hook); GC.KeepAlive(_callback); }
    }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    // Read only UI Automation geometry; never request item names or file contents.
    public static IconSnapshot Read()
    {
        try
        {
            IntPtr list = IntPtr.Zero;
            EnumWindows((h, _) => {
                var view = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (view != IntPtr.Zero) list = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
                return list == IntPtr.Zero;
            }, IntPtr.Zero);
            if (list == IntPtr.Zero) return new(false, Array.Empty<Rect>());
            ListHandle = list;
            if (!IsWindowVisible(list)) return new(true, Array.Empty<Rect>());
            var root = AutomationElement.FromHandle(list);
            var children = root.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
            var result = new List<Rect>();
            foreach (AutomationElement child in children)
            {
                if (child.Current.IsOffscreen) continue;
                var r = child.Current.BoundingRectangle;
                if (!r.IsEmpty && r.Width > 0 && r.Height > 0) result.Add(r);
            }
            return new(true, result);
        }
        catch { return new(false, Array.Empty<Rect>()); }
    }
}
