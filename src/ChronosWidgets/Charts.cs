using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;

namespace ChronosWidgets;
public sealed class Chart : FrameworkElement
{
    readonly List<JsonObject> _points;
    readonly Skin _skin;
    readonly string _key;
    readonly bool _both;
    public Chart(List<JsonObject> points, Skin skin, string key = "cpu", bool both = true)
    {
        _points = points;
        _skin = skin;
        _key = key;
        _both = both;
        Height = 48;
        MinHeight = 20;
        ClipToBounds = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight;
        if (w < 2 || h < 2)
            return;
        var grid = new Pen(_skin.Line, .6);
        foreach (var y in new[]
        {
            .15,
            .5,
            .85
        }

        )
            dc.DrawLine(grid, new(0, h * y), new(w, h * y));
        if (_points.Count < 2)
            return;
        void Draw(string key, Brush color, bool percent)
        {
            var values = _points.Select(p => p[key] == null ? double.NaN : p.N(key)).ToArray();
            double ceiling = percent ? 100 : Math.Max(1, values.Where(double.IsFinite).DefaultIfEmpty(1).Max() * 1.05);
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                bool started = false;
                for (int i = 0; i < values.Length; i++)
                {
                    if (!double.IsFinite(values[i]))
                    {
                        started = false;
                        continue;
                    }

                    var p = new Point(w * i / (values.Length - 1), h * (.95 - .9 * Math.Clamp(values[i] / ceiling, 0, 1)));
                    if (!started)
                    {
                        g.BeginFigure(p, false, false);
                        started = true;
                    }
                    else
                        g.LineTo(p, true, false);
                }
            }

            geometry.Freeze();
            dc.DrawGeometry(null, new Pen(color, 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, geometry);
        }

        Draw(_key, _skin.Accent, _key is "cpu" or "mem" or "disk");
        if (_both)
            Draw("mem", UI.Brush(_skin.Dark ? "#9FE0CD" : "#317969"), true);
    }
}
