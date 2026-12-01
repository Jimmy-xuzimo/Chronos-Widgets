using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace ChronosWidgets;

public sealed class ExclusionZone
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}
public sealed class ScreenLayout
{
    public string Monitor { get; set; } = "";
    public int Page { get; set; }
    public double ContentScale { get; set; } = 1;
    public List<ExclusionZone> Exclusions { get; set; } = new();
}
public sealed record AdaptivePlacement(string Id, string Monitor, int Page, Rect Pixels, bool Compact, int Density = 0);
public sealed record AdaptiveScreen(Display Display, Rect Budget, Rect Pager, int Pages, IReadOnlyList<AdaptivePlacement> Items, IReadOnlyList<Rect> Obstacles, string Status);

// Pure physical-pixel planner. Never modifies persisted component preferences.
public static class AdaptiveLayout
{
    public const double BudgetFraction = .30;
    public static AdaptiveScreen Plan(Display display, IEnumerable<WidgetConfig> source, ScreenLayout settings, IReadOnlyList<Rect> icons, bool iconsKnown)
    {
        var work=display.Work;
        var budget=new Rect(work.Right-work.Width*BudgetFraction,work.Top,work.Width*BudgetFraction,work.Height);
        var items=source.ToList();
        var obstacles=icons.Select(r=>{r.Inflate(12*display.Scale,12*display.Scale);return r;}).ToList();
        obstacles.AddRange(settings.Exclusions.Select(z=>new Rect(work.X+z.X*work.Width,work.Y+z.Y*work.Height,z.Width*work.Width,z.Height*work.Height)));
        AdaptiveScreen Empty(string status)=>new(display,budget,Rect.Empty,0,Array.Empty<AdaptivePlacement>(),obstacles,status);
        if(!iconsKnown)return Empty("等待图标边界 · 安全收起");
        if(items.Count==0)return Empty("尚未添加组件");
        double factor=Math.Min(work.Width/1920,work.Height/1080)*settings.ContentScale;
        double margin=6*display.Scale,gap=6*display.Scale;
        var inner=budget;inner.Inflate(-margin,-margin);
        if(inner.Width<=0||inner.Height<=0)return Empty("工作区不足 · 安全收起");
        var dashboard = ArrangeDashboard(display, items, inner, gap, settings.ContentScale, obstacles);
        if (dashboard != null)
            return new(display, budget, Rect.Empty, 1, dashboard, obstacles, "整齐分行 · 设备并排 · 右侧 30%");
        for(int density=0;density<=3;density++)
        {
            double minimumWidth=(density==0?160:density==1?120:density==2?80:32)*display.Scale*(density<2?settings.ContentScale:1);
            double cellHeight=(density==0?168:density==1?120:density==2?60:36)*Math.Max(display.Scale*(density<2?settings.ContentScale:1),density<2?factor:display.Scale);
            var candidates=density<2?new[]{3,2,4,1,5,6}:new[]{3,4,2,5,6,1,8,10,12,16};
            foreach(int columns in candidates)
            {
                double cellWidth=(inner.Width-gap*(columns-1))/columns;
                if(cellWidth<minimumWidth||cellHeight>inner.Height)continue;
                int rows=(int)Math.Floor((inner.Height+gap)/(cellHeight+gap));
                var occupied=new List<Rect>(obstacles);var placements=new List<AdaptivePlacement>();
                foreach(var item in items)
                {
                    bool wide=item.Kind==WidgetKind.NextClass || WidgetRenderer.IsList(item.Kind) && !(item.Kind==WidgetKind.Website && item.Binding!="");
                    int span=density>=2?1:Math.Min(columns,wide?2:1);
                    if(density==0&&item.Width>=600)span=Math.Min(columns,3);
                    int tall=density==0&&item.Height>=300?2:1;
                    Rect chosen=Rect.Empty;
                    // Row-major mosaic: compact modules use one cell, reading modules span two.
                    for(int y=0;y+tall<=rows&&chosen.IsEmpty;y++)
                        for(int x=columns-span;x>=0;x--)
                        {
                            var candidate=new Rect(inner.Left+x*(cellWidth+gap),inner.Top+y*(cellHeight+gap),span*cellWidth+(span-1)*gap,tall*cellHeight+(tall-1)*gap);
                            var clearance=candidate;clearance.Inflate(gap/2,gap/2);
                            if(occupied.Any(o=>clearance.IntersectsWith(o)))continue;
                            chosen=candidate;break;
                        }
                    if(chosen.IsEmpty)break;
                    placements.Add(new(item.Id,display.Id,0,chosen,density>0,density));occupied.Add(chosen);
                }
                if(placements.Count==items.Count)
                    return new(display,budget,Rect.Empty,1,placements,obstacles,density==0?"已适配 · 单页网格 · 右侧 30%":density==3?"单页概览 · 悬停查看详情":"紧凑单页 · 自动缩放 · 右侧 30%");
            }
        }
        return Empty("图标或避让区占满空间 · 安全收起，可编辑避让区域");
    }

    static List<AdaptivePlacement>? ArrangeDashboard(Display display, List<WidgetConfig> widgets,
        Rect area, double gap, double contentScale, IReadOnlyList<Rect> obstacles)
    {
        var devices = widgets.Where(w => w.Kind == WidgetKind.Device).ToArray();
        if (devices.Length != 3 || widgets.Count > 12 || (area.Width - 2 * gap) / display.Scale < 300)
            return null;

        var top = widgets.Where(w => w.Kind is WidgetKind.ClockWeather or WidgetKind.NextClass).ToList();
        var reading = widgets.Where(w => !devices.Contains(w) && !top.Contains(w))
            .OrderBy(w => w.Kind switch
            {
                WidgetKind.Website => 0,
                WidgetKind.Entries => 1,
                WidgetKind.News => 2,
                WidgetKind.Alerts => 3,
                _ => 4
            }).ToArray();
        var rows = new List<(WidgetConfig[] Items, double Height, int[]? Units)>();
        foreach (var pair in top.OrderBy(w => w.Kind == WidgetKind.ClockWeather ? 0 : 1).Chunk(2))
            rows.Add((pair, 126, pair.Length == 2 ? new[] { 2, 3 } : null));
        rows.Add((devices, 118, null));
        foreach (var pair in reading.Chunk(2))
        {
            double height = pair.Any(w => w.Height >= 300) ? 216 : 164;
            bool weightNews = pair.Length == 2 && pair[0].Kind == WidgetKind.News && pair[1].Kind == WidgetKind.Alerts;
            rows.Add((pair, height, weightNews ? new[] { 2, 1 } : null));
        }

        var placements = new List<AdaptivePlacement>();
        double y = area.Top;
        foreach (var row in rows)
        {
            double available = area.Width - (row.Items.Length - 1) * gap;
            double height = row.Height * display.Scale * Math.Max(.86, contentScale);
            var strip = new Rect(area.Left, y, area.Width, height);
            while (true)
            {
                if (strip.Bottom > area.Bottom) return null;
                var clearance = strip;
                clearance.Inflate(gap / 2, gap / 2);
                var blocker = obstacles.FirstOrDefault(r => r.IntersectsWith(clearance), Rect.Empty);
                if (blocker.IsEmpty) break;
                strip.Y = blocker.Bottom + gap;
            }

            double x = strip.Left;
            for (int i = 0; i < row.Items.Length; i++)
            {
                double width = row.Units == null
                    ? available / row.Items.Length
                    : available * row.Units[i] / row.Units.Sum();
                var widget = row.Items[i];
                var pixels = new Rect(x, strip.Top, width, height);
                int density = width / display.Scale < 145 || height / display.Scale < 110 ? 1 : 0;
                placements.Add(new(widget.Id, display.Id, 0, pixels, density > 0, density));
                x += width + gap;
            }
            y = strip.Bottom + gap;
        }
        return placements;
    }
}
