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
    public List<ExclusionZone> Exclusions { get; set; } = new();
}
public sealed record AdaptivePlacement(string Id, string Monitor, int Page, Rect Pixels, bool Compact);
public sealed record AdaptiveScreen(Display Display, Rect Budget, Rect Pager, int Pages, IReadOnlyList<AdaptivePlacement> Items, IReadOnlyList<Rect> Obstacles, string Status);

// Pure physical-pixel planner. Never modifies persisted component preferences.
public static class AdaptiveLayout
{
    public const double BudgetFraction = .30;
    public static AdaptiveScreen Plan(Display display, IEnumerable<WidgetConfig> source, ScreenLayout settings, IReadOnlyList<Rect> icons, bool iconsKnown)
    {
        var work = display.Work;
        var budget = new Rect(work.Right - work.Width * BudgetFraction, work.Top, work.Width * BudgetFraction, work.Height);
        var items = source.ToList();
        var obstacles = icons.Select(r => { r.Inflate(12 * display.Scale, 12 * display.Scale); return r; }).ToList();
        obstacles.AddRange(settings.Exclusions.Select(z => new Rect(work.X + z.X * work.Width, work.Y + z.Y * work.Height, z.Width * work.Width, z.Height * work.Height)));
        AdaptiveScreen Empty(string status) => new(display, budget, Rect.Empty, 0, Array.Empty<AdaptivePlacement>(), obstacles, status);
        if (!iconsKnown) return Empty("等待桌面图标边界 · 已收起到托盘");
        if (items.Count == 0) return Empty("尚未添加组件");
        double margin = 6 * display.Scale, gap = 8 * display.Scale;
        var inner = budget; inner.Inflate(-margin, -margin);
        if (inner.Width < 180 * display.Scale || inner.Height < 184 * display.Scale) return Empty("工作区不足 · 已收起到托盘");
        double factor = Math.Min(work.Width / 1920, work.Height / 1080);
        Rect Find(double width, double height, IReadOnlyList<Rect> occupied, Rect region)
        {
            // Rightmost column first, top to bottom; next column continues left.
            double stride = Math.Max(4, 4 * display.Scale);
            for (double right = region.Right; right - width >= region.Left - .1; right -= width + gap)
                for (double y = region.Top; y + height <= region.Bottom + .1; y += stride)
                {
                    var candidate = new Rect(right - width, y, width, height);
                    var clearance = candidate; clearance.Inflate(gap / 2, gap / 2);
                    if (!occupied.Any(o => clearance.IntersectsWith(o))) return candidate;
                }
            return Rect.Empty;
        }
        List<AdaptivePlacement>? Pack(bool compact, Rect pager)
        {
            var placed = new List<AdaptivePlacement>();
            int page = 0; var occupied = new List<Rect>(obstacles);
            if (!pager.IsEmpty) occupied.Add(pager);
            foreach (var item in items)
            {
                double width = Math.Min(inner.Width, Math.Max(180 * display.Scale, Math.Min(item.Width, 440) * factor));
                double height = compact ? 168 * Math.Max(display.Scale, factor) : Math.Max(184 * display.Scale, Math.Min(item.Height, 360) * factor);
                Rect target = Find(width, height, occupied, inner);
                if (target.IsEmpty)
                {
                    page++; occupied = new(obstacles); if (!pager.IsEmpty) occupied.Add(pager);
                    target = Find(width, height, occupied, inner);
                }
                if (target.IsEmpty) return null;
                placed.Add(new(item.Id, display.Id, page, target, compact)); occupied.Add(target);
            }
            return placed;
        }
        var normal = Pack(false, Rect.Empty);
        var compactPlan = Pack(true, Rect.Empty);
        var plan = normal != null && normal.All(p => p.Page == 0) ? normal : compactPlan;
        if (plan == null) return Empty("图标或避让区占满可用空间 · 已收起到托盘");
        Rect pagerBounds = Rect.Empty;
        if (plan.Any(p => p.Page > 0))
        {
            // Reserve pager before packing, so controls cannot overlap cards or icons.
            double pw = Math.Min(inner.Width, 240 * display.Scale), ph = 36 * display.Scale;
            for (double bottom = inner.Bottom; bottom - ph >= inner.Top; bottom -= 4 * display.Scale)
            {
                var r = new Rect(inner.Right - pw, bottom - ph, pw, ph);
                if (!obstacles.Any(o => r.IntersectsWith(o))) { pagerBounds = r; break; }
            }
            if (pagerBounds.IsEmpty) return Empty("没有安全的翻页位置 · 已收起到托盘");
            plan = Pack(true, pagerBounds);
            if (plan == null) return Empty("避让后空间不足 · 已收起到托盘");
        }
        int pages = plan.Max(p => p.Page) + 1;
        return new(display, budget, pagerBounds, pages, plan, obstacles, pages > 1 ? $"已分页 · {pages} 页 · 右侧 30%" : "已适配 · 右侧 30%");
    }
}
