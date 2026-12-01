using System.Text.Json;
using System.IO;
using System.Windows;
using ChronosWidgets;

public static class AdaptiveChecks
{
    static void Assert(bool condition,string message) { if(!condition)throw new Exception("Adaptive layout: "+message); }
    public static void Run()
    {
        int cases=0;
        foreach(var resolution in new[]{(1920,1080),(2560,1440),(2880,1800),(3072,1920),(3840,2160),(3440,1440),(1080,1920),(1280,720)})
        foreach(var dpi in new[]{1d,1.25,1.5,1.75,2,2.5,3})
        foreach(int count in new[]{1,6,20,50})
        {
            var display=new Display("test","fictional",new(-500,20,resolution.Item1,resolution.Item2),new(-500,20,resolution.Item1,resolution.Item2-48),dpi);
            var widgets=Enumerable.Range(0,count).Select(i=>new WidgetConfig{Monitor="test",Locked=i%2==0}).ToList();
            string before=JsonSerializer.Serialize(widgets);
            foreach(bool obstructed in new[]{false,true})
            {
                var icons=obstructed?new[]{new Rect(display.Work.Right-80,display.Work.Y+100,80,180)}:Array.Empty<Rect>();
                var plan=AdaptiveLayout.Plan(display,widgets,new(),icons,true);
                Assert(plan.Budget.Width/display.Work.Width<=1d/3,"budget exceeds third");
                if(plan.Pages>0)Assert(plan.Items.Count==count,"component lost in single-page layout");
                Assert(plan.Pages<=1&&plan.Items.All(i=>i.Page==0)&&plan.Pager.IsEmpty,"single-page layout must never create paging");
                foreach(var item in plan.Items)
                {
                    Assert(plan.Budget.Contains(item.Pixels),"widget outside budget");
                    Assert(!plan.Obstacles.Any(r=>r.IntersectsWith(item.Pixels)),"widget covers obstacle");
                    Assert(!plan.Items.Any(other=>other.Id!=item.Id&&other.Page==item.Page&&other.Pixels.IntersectsWith(item.Pixels)),"widgets overlap");
                    if(!plan.Pager.IsEmpty)Assert(!plan.Pager.IntersectsWith(item.Pixels),"pager overlaps widget");
                }
                if(!plan.Pager.IsEmpty){Assert(plan.Budget.Contains(plan.Pager),"pager outside budget");Assert(!plan.Obstacles.Any(r=>r.IntersectsWith(plan.Pager)),"pager covers icons");}
                Assert(before==JsonSerializer.Serialize(widgets),"preferences mutated");cases++;
            }
            var hidden=AdaptiveLayout.Plan(display,widgets,new(),Array.Empty<Rect>(),false);
            Assert(hidden.Items.Count==0,"unknown geometry must fail closed");
            var full=AdaptiveLayout.Plan(display,widgets,new(),new[]{display.Work},true);
            Assert(full.Items.Count==0,"full obstacle must collapse");
            var repeat=AdaptiveLayout.Plan(display,widgets,new(),Array.Empty<Rect>(),true);
            Assert(before==JsonSerializer.Serialize(widgets),"repeated adaptation changes original size");
        }
        var mixed = new[] { WidgetKind.Device, WidgetKind.News, WidgetKind.ClockWeather,
            WidgetKind.Device, WidgetKind.NextClass, WidgetKind.Website, WidgetKind.Entries, WidgetKind.Device }
            .Select(kind => new WidgetConfig { Kind = kind }).ToArray();
        foreach (var (width, height, scale) in new[] { (1280, 720, 1d), (1920, 1080, 1.5), (3840, 2160, 1.5) })
        {
            var bounds = new Rect(-100, 0, width, height);
            var display = new Display("test", "fictional", bounds, bounds, scale);
            var board = AdaptiveLayout.Plan(display, mixed, new(), Array.Empty<Rect>(), true);
            var deviceCards = board.Items.Where(p => mixed.Any(w => w.Id == p.Id && w.Kind == WidgetKind.Device)).ToArray();
            Assert(board.Items.Count == mixed.Length && deviceCards.Length == 3, "dashboard omits components");
            Assert(deviceCards.Select(p => p.Pixels.Y).Distinct().Count() == 1, "three devices share one row");
            Assert(deviceCards.Select(p => p.Pixels.Width).Distinct().Count() == 1, "device cards have equal widths");
            Assert(board.Items.All(p => board.Budget.Contains(p.Pixels)), "dashboard exceeds budget");
        }
        var dir=Path.Combine(Path.GetTempPath(),"chronos-migration-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try{
            File.WriteAllText(Path.Combine(dir,"settings.json"),"{\"SchemaVersion\":1,\"Widgets\":[{\"Kind\":\"Device\",\"Binding\":\"fictional\",\"Monitor\":\"screen\",\"Locked\":true}]}");
            var migrated=new Storage(dir).Load();Assert(migrated.SchemaVersion==2&&migrated.Widgets[0].Binding=="fictional"&&migrated.Widgets[0].Locked,"v1 migration lost data");Assert(File.Exists(Path.Combine(dir,"settings.v1.backup.json")),"migration missing backup");
            migrated.Screens.Add(new(){Monitor="private-screen",Exclusions=new(){new(){X=.7,Y=.1,Width=.1,Height=.1}}});
            Assert(!Storage.Export(migrated).Contains("private-screen"),"export leaks screen identity");
        }finally{Directory.Delete(dir,true);}
        Console.WriteLine($"PASS adaptive matrix: {cases} layouts; unknown/full obstacles, single-page mosaic, migration, no cumulative resize");
    }
}
