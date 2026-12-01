using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;

namespace ChronosWidgets;
public static class AdaptiveValidation
{
    // Only called with --demo, --validate-adaptive and an explicit isolated directory.
    public static async Task Run(App app)
    {
        var errors=new System.Collections.Generic.List<string>();
        var samples=new System.Collections.Generic.List<object>();
        try
        {
            await app.Workspace!.Detect(); app.Workspace.Reflow(); await Task.Delay(700);
            var original = app.Settings.Widgets.Select(w => w.Copy()).ToList();
            foreach(int count in new[]{original.Count,20})
            {
                while(app.Settings.Widgets.Count<count) app.Settings.Widgets.Add(new(){Kind=WidgetKind.Device,Binding="nas-demo",Monitor=Display.All()[0].Id});
                // Import creates missing windows but uses only this isolated demo profile.
                app.Import(app.Settings);app.Manager.Hide();app.Workspace.Reflow();await Task.Delay(700);
                foreach(var screen in app.Workspace.Screens)
                {
                    if(screen.Pages==0)errors.Add(screen.Status);
                    foreach(var item in screen.Items.Where(p=>app.Workspace.IsOnPage(p.Id)))
                    {
                        var window=app.Windows[item.Id];Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var r);
                        var actual=new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
                        var tolerance=screen.Budget;tolerance.Inflate(1,1);
                        if(!tolerance.Contains(actual))errors.Add("native bounds exceed budget");
                        if(screen.Obstacles.Any(o=>o.IntersectsWith(actual)))errors.Add("native bounds cover obstacle");
                        var handle = new WindowInteropHelper(window).Handle;
                        var desktop = DesktopAttachment.FindDesktop();
                        if (!window.Config.Topmost && desktop != IntPtr.Zero)
                        {
                            if (Native.GetWindow(handle, 4) == desktop || (Native.GetWindowLongPtr(handle, -16).ToInt64() & 0x40000000L) != 0)
                                errors.Add("widget became owned by Explorer");
                            for (var sibling = Native.GetWindow(desktop, 3); sibling != handle; sibling = Native.GetWindow(sibling, 3))
                            {
                                if (sibling == IntPtr.Zero || !app.Windows.Values.Any(w => new WindowInteropHelper(w).Handle == sibling))
                                {
                                    errors.Add("widget not in contiguous desktop layer");
                                    break;
                                }
                            }
                        }
                    }
                }
                var visible = app.Windows.Values.Where(w => w.IsVisible).ToArray();
                if (visible.Length != count) errors.Add("planned widget count does not match visible count");
                if (count == original.Count)
                {
                    var devices = app.Workspace.Screens.SelectMany(s => s.Items)
                        .Where(p => app.Windows[p.Id].Config.Kind == WidgetKind.Device).ToArray();
                    if (devices.Length != 3 || devices.Select(p => (p.Monitor, p.Pixels.Y, p.Pixels.Width)).Distinct().Count() != 1)
                        errors.Add("three device cards did not align on the desktop");
                }
                var handles = visible.Select(w => new WindowInteropHelper(w).Handle).ToArray();
                int hidden = 0;
                foreach (var window in visible) window.IsVisibleChanged += (_, _) => { if (!window.IsVisible) hidden++; };
                await app.Workspace.Detect();
                app.Workspace.Reflow();
                if (hidden != 0 || !handles.SequenceEqual(visible.Select(w => new WindowInteropHelper(w).Handle)))
                    errors.Add("unchanged desktop detection recreated or hid widgets");
                var process=Process.GetCurrentProcess();var cpu=process.TotalProcessorTime;var watch=Stopwatch.StartNew();await Task.Delay(5000);process.Refresh();
                samples.Add(new{widgets=count,seconds=watch.Elapsed.TotalSeconds,cpuPercentOfMachine=(process.TotalProcessorTime-cpu).TotalSeconds/watch.Elapsed.TotalSeconds/Environment.ProcessorCount*100,workingSetMiB=process.WorkingSet64/1048576d,visible=app.Windows.Values.Count(w=>w.IsVisible)});
            }
        }
        catch(Exception e){errors.Add(e.GetType().Name+": "+e.Message);}
        File.WriteAllText(Path.Combine(app.Store.DirectoryPath,"adaptive-validation.json"),JsonSerializer.Serialize(new{samples,errors,screens=app.Workspace?.Screens.Select(s=>new{width=s.Display.Work.Width,height=s.Display.Work.Height,scale=s.Display.Scale,pages=s.Pages,obstacles=s.Obstacles.Count,status=s.Status})},Json.Options));
        app.ExitApp();
    }
}
