using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace ChronosWidgets;
public sealed record SnapResult(Point Position, bool Snapped);
public sealed record Arrangement(bool Success, IReadOnlyList<WidgetConfig> Widgets, string Message);
public static class LayoutEngine
{
    public const double Gap = 12;
    public const double Margin = 24;
    public static SnapResult Snap(WidgetConfig moving, IEnumerable<WidgetConfig> widgets, double width, double height, bool gridOnRelease, double threshold = 12)
    {
        double maxX = Math.Max(0, width - moving.Width), maxY = Math.Max(0, height - moving.Height);
        double x = Math.Clamp(moving.X, 0, maxX), y = Math.Clamp(moving.Y, 0, maxY);
        if (gridOnRelease)
        {
            x = Math.Round(x / Gap) * Gap;
            y = Math.Round(y / Gap) * Gap;
        }

        var xs = new List<double>
        {
            0,
            maxX
        };
        var ys = new List<double>
        {
            0,
            maxY
        };
        foreach (var other in widgets.Where(w => w.Id != moving.Id && w.Monitor == moving.Monitor))
        {
            if (other.Y <= y + moving.Height + Gap && other.Y + other.Height >= y - Gap)
                xs.AddRange(new[] { other.X, other.X + other.Width - moving.Width, other.X - moving.Width - Gap, other.X + other.Width + Gap });
            if (other.X <= x + moving.Width + Gap && other.X + other.Width >= x - Gap)
                ys.AddRange(new[] { other.Y, other.Y + other.Height - moving.Height, other.Y - moving.Height - Gap, other.Y + other.Height + Gap });
        }

        double Choose(List<double> values, double current, double max) => values.Where(v => v >= 0 && v <= max && Math.Abs(v - current) <= threshold).OrderBy(v => Math.Abs(v - current)).Cast<double?>().FirstOrDefault() ?? current;
        double snappedX = Choose(xs, x, maxX), snappedY = Choose(ys, y, maxY);
        return new(new(Math.Clamp(snappedX, 0, maxX), Math.Clamp(snappedY, 0, maxY)), Math.Abs(snappedX - moving.X) > .01 || Math.Abs(snappedY - moving.Y) > .01);
    }

    // Work on copies: failure never partially moves the user's layout or changes bindings.
    public static Arrangement Arrange(IEnumerable<WidgetConfig> widgets, IReadOnlyList<Display> displays)
    {
        var copy = widgets.Select(w => w.Copy()).ToList();
        if (displays.Count == 0)
            return new(false, copy, "没有可用显示器");
        foreach (var display in displays)
        {
            var group = copy.Where(w => (displays.FirstOrDefault(d => d.Id == w.Monitor) ?? displays[0]).Id == display.Id).ToList();
            if (group.Count == 0)
                continue;
            double width = display.Work.Width / display.Scale, height = display.Work.Height / display.Scale;
            var locked = group.Where(w => w.Locked).Select(w => new Rect(Math.Clamp(w.X, 0, Math.Max(0, width - Math.Min(w.Width, width))), Math.Clamp(w.Y, 0, Math.Max(0, height - Math.Min(w.Height, height))), Math.Min(w.Width, width), Math.Min(w.Height, height))).ToList();
            var movable = group.Where(w => !w.Locked).ToList();
            if (movable.Count == 0)
                continue;
            int maxColumns = (int)Math.Floor((width - Margin * 2 + Gap) / (240 + Gap));
            if (maxColumns < 1 || height < 144 + Margin * 2)
                return new(false, copy, "屏幕工作区太小，无法自动排布");
            int preferred = Math.Clamp((int)Math.Ceiling(Math.Sqrt(group.Count * width / height * 224 / 320)), 1, maxColumns);
            bool fitted = false;
            foreach (int columns in Enumerable.Range(1, maxColumns).OrderBy(c => Math.Abs(c - preferred)))
            {
                int rows = (int)Math.Ceiling(group.Count / (double)columns);
                double cellWidth = Math.Min(320, (width - Margin * 2 - Gap * (columns - 1)) / columns);
                double cellHeight = Math.Min(224, (height - Margin * 2 - Gap * (rows - 1)) / rows);
                if (cellWidth < 240 || cellHeight < 144)
                    continue;
                int availableRows = (int)Math.Floor((height - Margin * 2 + Gap) / (cellHeight + Gap));
                var occupied = new List<Rect>(locked);
                var pending = new List<(WidgetConfig Item, Rect Bounds)>();
                foreach (var item in movable)
                {
                    double w = Math.Min(item.Width, cellWidth), h = Math.Min(item.Height, cellHeight);
                    Rect? chosen = null;
                    for (int row = 0; row < availableRows && chosen == null; row++)
                        for (int col = 0; col < columns; col++)
                        {
                            double right = width - Margin - col * (cellWidth + Gap);
                            var candidate = new Rect(right - w, Margin + row * (cellHeight + Gap), w, h);
                            var clearance = candidate;
                            clearance.Inflate(Gap / 2, Gap / 2);
                            if (!occupied.Any(r => clearance.IntersectsWith(r)))
                            {
                                chosen = candidate;
                                break;
                            }
                        }

                    if (chosen is not Rect target)
                        break;
                    occupied.Add(target);
                    pending.Add((item, target));
                }

                if (pending.Count != movable.Count)
                    continue;
                foreach (var(item, target)in pending)
                {
                    item.X = target.X;
                    item.Y = target.Y;
                    item.Width = target.Width;
                    item.Height = target.Height;
                    item.Monitor = display.Id;
                }

                fitted = true;
                break;
            }

            if (!fitted)
                return new(false, copy, "可用空间不足；请减少组件或解除部分位置锁定后重试。原布局未改变。");
        }

        return new(true, copy, "已自动排布；已锁定的组件保持原位。可撤销本次排布。");
    }
}
