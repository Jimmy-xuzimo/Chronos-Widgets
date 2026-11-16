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
            foreach(int count in new[]{6,20})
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
                    }
                    if(screen.Pages>1){app.Workspace.ChangePage(screen.Display.Id,1);app.Workspace.ChangePage(screen.Display.Id,-1);}
                }
                var process=Process.GetCurrentProcess();var cpu=process.TotalProcessorTime;var watch=Stopwatch.StartNew();await Task.Delay(5000);process.Refresh();
                samples.Add(new{widgets=count,seconds=watch.Elapsed.TotalSeconds,cpuPercentOfMachine=(process.TotalProcessorTime-cpu).TotalSeconds/watch.Elapsed.TotalSeconds/Environment.ProcessorCount*100,workingSetMiB=process.WorkingSet64/1048576d,visible=app.Windows.Values.Count(w=>w.IsVisible)});
            }
        }
        catch(Exception e){errors.Add(e.GetType().Name+": "+e.Message);}
        File.WriteAllText(Path.Combine(app.Store.DirectoryPath,"adaptive-validation.json"),JsonSerializer.Serialize(new{samples,errors,screens=app.Workspace?.Screens.Select(s=>new{width=s.Display.Work.Width,height=s.Display.Work.Height,scale=s.Display.Scale,pages=s.Pages,obstacles=s.Obstacles.Count,status=s.Status})},Json.Options));
        app.ExitApp();
    }
}
