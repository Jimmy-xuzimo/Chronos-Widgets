using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using ShapePath = System.Windows.Shapes.Path;

namespace ChronosWidgets;
public sealed record Palette(string Id, string Name, string G1, string G2, string Accent, string DarkAccent);
public static class Themes
{
    public static readonly Palette[] All =
    {
        new("macaron", "工作台蓝", DesktopDesign.Palette("workbenchLight", "edge"), DesktopDesign.Palette("workbenchLight", "edge2"), DesktopDesign.Palette("workbenchLight", "accent"), DesktopDesign.Palette("workbenchDark", "accent")),
        new("graphite", "石墨灰", "#E4E8EF", "#F1F5F9", "#334155", "#CBD5E1"),
        new("arknights", "明日方舟", DesktopDesign.Palette("arknightsLight", "edge"), DesktopDesign.Palette("arknightsLight", "edge2"), DesktopDesign.Palette("arknightsLight", "accent"), DesktopDesign.Palette("arknightsDark", "accent")),
        new("mint", "薄荷绿", "#C6E9DD", "#D5E7F3", "#246850", "#8EDFC0"),
        new("sky", "天空蓝", "#C8DEF5", "#D8CFF1", "#375FA1", "#A5C7FA"),
        new("lavender", "薰衣紫", "#D9D0EF", "#EEE0EF", "#655192", "#C7B6F1"),
        new("peach", "蜜桃橙", "#F2D5C1", "#ECD2D7", "#87503B", "#F2C4A9"),
        new("rose", "玫瑰粉", "#EBCDdd", "#E5D9EE", "#8D4564", "#EDB2CF"),
        new("ice", "冰川青", "#C5E6EC", "#D1DDF1", "#2C647B", "#A1DCEA"),
        new("lemon", "奶油黄", "#EEE7BD", "#DCE8C9", "#606C30", "#D9DF9C"),
        new("cocoa", "可可棕", "#E8D8CA", "#E6DFD6", "#725344", "#DEC5B4"),
        new("industrial", "工业废土", "#D6D0C3", "#C8C5BC", "#8C421C", "#F4B47D")
    };
    public static readonly string[] Ids = All.Select(p => p.Id).ToArray();
}

public sealed class Skin
{
    public Palette Palette { get; }
    public bool Dark { get; }
    public bool Industrial => Palette.Id == "industrial";
    public bool Tactical => Palette.Id == "arknights";

    public Skin(string id, bool dark)
    {
        Palette = Themes.All.FirstOrDefault(t => t.Id == id) ?? Themes.All[0];
        Dark = dark;
    }

    SolidColorBrush Tone(string role) =>
        UI.Brush(DesktopDesign.Palette((Tactical ? "arknights" : "workbench") + (Dark ? "Dark" : "Light"), role));
    public SolidColorBrush Ink => Tone("ink");
    public SolidColorBrush Muted => Industrial && !Dark ? UI.Brush("#293647") : Tone("muted");
    public SolidColorBrush Accent => UI.Brush(Dark ? Palette.DarkAccent : Palette.Accent);
    public SolidColorBrush Line => Tone("line");
    public SolidColorBrush Canvas => Industrial ? UI.Brush(Dark ? "#191B1B" : "#E6E1D5") : Tone("canvas");
    public SolidColorBrush Surface => Industrial ? UI.Brush(Dark ? "#242725" : "#F0EDE5") : Tone("surface");
    public SolidColorBrush Good => Tone("good");
    public SolidColorBrush Warning => Tone("warning");
    public SolidColorBrush Danger => Tone("danger");
    public SolidColorBrush Tint => new(Mix(Surface.Color, Accent.Color, Dark ? .18 : .09));
    public double Radius => Tactical ? 2 : Industrial ? 5 : 16;
    public double ControlRadius => Tactical ? 2 : Industrial ? 3 : 8;
    public FontFamily NumericFont => Tactical ? new FontFamily("Cascadia Mono, Consolas") : DesktopDesign.Font;
    public Skin ForWidget(WidgetKind kind) => Palette.Id != "macaron" ? this : new(kind switch
    {
        WidgetKind.News => "lavender",
        WidgetKind.Website => "mint",
        WidgetKind.Entries => "ice",
        WidgetKind.NextClass or WidgetKind.Today => "peach",
        WidgetKind.Alerts => "rose",
        _ => "macaron"
    }, Dark);
    public Brush Backdrop => Tactical ? TacticalGrid(opaque: true) : new LinearGradientBrush(
        Mix(Canvas.Color, UI.Color(Palette.G1), Dark ? .07 : .45), Canvas.Color, 115);

    public Brush TacticalGrid(bool opaque = false)
    {
        var bounds = new Rect(0, 0, 22, 22);
        var pattern = new DrawingGroup();
        using (var drawing = pattern.Open())
        {
            drawing.DrawRectangle(opaque ? Canvas : Brushes.Transparent, null, bounds);
            var pen = new Pen(UI.Brush(Dark ? "#11A6BCDF" : "#181E293B"), 1);
            drawing.DrawLine(pen, new Point(0, .5), new Point(22, .5));
            drawing.DrawLine(pen, new Point(.5, 0), new Point(.5, 22));
        }
        var brush = new DrawingBrush(pattern)
        {
            Viewbox = bounds, ViewboxUnits = BrushMappingMode.Absolute,
            Viewport = bounds, ViewportUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile
        };
        brush.Freeze();
        return brush;
    }

    public Brush Card(double transparency)
    {
        // A stable reading surface over both black and white wallpapers.
        double alpha = 1 - .20 * Math.Sqrt(Math.Clamp(transparency, 0, 100) / 100);
        var baseColor = Surface.Color;
        var highlight = Mix(baseColor, UI.Color(Palette.G1), Dark ? .10 : .36);
        var lowerEdge = Mix(baseColor, UI.Color(Palette.G2), Dark ? .07 : .30);
        baseColor.A = (byte)(255 * alpha);
        highlight.A = baseColor.A;
        lowerEdge.A = baseColor.A;
        var brush = new LinearGradientBrush(
            new GradientStopCollection { new(highlight, 0), new(baseColor, .45), new(lowerEdge, 1) },
            new Point(0, 0), new Point(1, 1));
        brush.Freeze();
        return brush;
    }

    public static Color Mix(Color a, Color b, double t) => System.Windows.Media.Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}

public static class UI
{
    public static Color Color(string value) => (Color)ColorConverter.ConvertFromString(value)!;
    public static SolidColorBrush Brush(string value) => new(Color(value));
    public static TextBlock Text(string text, Skin s, double size = 14, bool bold = false, bool muted = false) => new()
    {
        Text = text,
        FontSize = Math.Max(10,size),
        Foreground = muted ? s.Muted : s.Ink,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        FontFamily = DesktopDesign.Font,
        TextWrapping = TextWrapping.Wrap,
        TextTrimming = TextTrimming.CharacterEllipsis,
        LineHeight = Math.Max(10,size) * 1.5
    };
    public static TextBlock Caption(string text, Skin s) => Text(text, s, 12, false, true);
    public static Border Panel(UIElement child, Skin s, double padding = 16) => new()
    {
        Child = child,
        Background = s.Surface,
        BorderBrush = s.Line,
        BorderThickness = new(1),
        CornerRadius = new(s.Radius),
        Padding = new(padding),
        Margin = new(0, 0, 0, 12)
    };
    public static Button Button(string text, Skin s, Action action, bool primary = false)
    {
        var b = new Button
        {
            Content = text,
            Padding = new Thickness(14, 8, 14, 8),
            MinHeight = DesktopDesign.Number("buttonHeight"),
            Margin = new(0, 0, 8, 6),
            Background = primary ? s.Accent : s.Surface,
            Foreground = primary ? (s.Dark ? Brush("#17212D") : Brush("#FFFFFF")) : s.Ink,
            BorderBrush = s.Line,
            BorderThickness = new(1),
            FontSize = 13,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(s.ControlRadius));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        border.AppendChild(presenter);
        b.Template = new ControlTemplate(typeof(Button))
        {
            VisualTree = border
        };
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        b.VerticalContentAlignment = VerticalAlignment.Center;
        b.FontWeight = FontWeights.SemiBold;
        b.Click += (_, _) => action();
        b.MouseEnter += (_, _) => Fade(b, .83, 140);
        b.MouseLeave += (_, _) => Fade(b, 1, 140);
        return b;
    }

    public static ScrollViewer Scroll(UIElement child, Skin skin)
    {
        var scroll = new ScrollViewer
        {
            Content = child,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            PanningMode = PanningMode.VerticalOnly
        };
        scroll.Resources[typeof(ScrollBar)] = ScrollBarStyle(skin);
        return scroll;
    }

    static Style ScrollBarStyle(Skin skin)
    {
        // Keep native Track/Thumb drag behavior; only replace the chrome.
        var template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type ScrollBar}">
                <Track x:Name="PART_Track" Orientation="Vertical" IsDirectionReversed="True">
                    <Track.DecreaseRepeatButton>
                        <RepeatButton Command="ScrollBar.PageUpCommand" Opacity="0" />
                    </Track.DecreaseRepeatButton>
                    <Track.Thumb>
                        <Thumb Foreground="{Binding Foreground, RelativeSource={RelativeSource AncestorType=ScrollBar}}">
                            <Thumb.Template>
                                <ControlTemplate TargetType="{x:Type Thumb}">
                                    <Border CornerRadius="3" Margin="2,0,1,0" Background="{TemplateBinding Foreground}" />
                                </ControlTemplate>
                            </Thumb.Template>
                        </Thumb>
                    </Track.Thumb>
                    <Track.IncreaseRepeatButton>
                        <RepeatButton Command="ScrollBar.PageDownCommand" Opacity="0" />
                    </Track.IncreaseRepeatButton>
                </Track>
            </ControlTemplate>
            """);
        var style = new Style(typeof(ScrollBar));
        style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 8d));
        style.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Skin.Mix(skin.Surface.Color, skin.Muted.Color, .48))));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Button ListRow(string title, string subtitle, string icon, Skin skin, Action action,
        string? badge, Brush? badgeBrush, string? badgeTip)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new() { Width = new GridLength(27) });
        row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var symbol = new Border { Background = skin.Tint, CornerRadius = new(6), Width = 22, Height = 22,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Child = Icon(icon, skin, 13) };
        row.Children.Add(symbol);
        var copy = new StackPanel { Margin = new(0, 0, 6, 0) };
        var name = Text(title, skin, 13, true);
        name.TextWrapping = TextWrapping.NoWrap;
        copy.Children.Add(name);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var meta = Text(subtitle, skin, 11, false, true);
            meta.TextWrapping = TextWrapping.NoWrap;
            copy.Children.Add(meta);
        }
        Grid.SetColumn(copy, 1);
        row.Children.Add(copy);
        var trailing = Text(badge ?? "›", skin, badge == null ? 16 : 11, true);
        trailing.Foreground = badgeBrush ?? skin.Muted;
        trailing.VerticalAlignment = VerticalAlignment.Center;
        trailing.ToolTip = badgeTip;
        Grid.SetColumn(trailing, 2);
        row.Children.Add(trailing);

        var button = Button("", skin, action);
        button.Content = row;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.MinHeight = 37;
        button.Padding = new(4, 2, 5, 2);
        button.Margin = new(0, 0, 4, 2);
        button.BorderThickness = new(0);
        button.Background = Brushes.Transparent;
        button.MouseEnter += (_, _) => button.Background = skin.Tint;
        button.MouseLeave += (_, _) => button.Background = Brushes.Transparent;
        button.ToolTip = string.Join("\n", new[] { title, subtitle, badge }.Where(x => !string.IsNullOrEmpty(x)));
        System.Windows.Automation.AutomationProperties.SetName(button, title);
        return button;
    }

    public static CheckBox Check(string text, bool value, Skin s, Action<bool> changed)
    {
        var c = new CheckBox
        {
            Content = text,
            IsChecked = value,
            Foreground = s.Ink,
            Margin = new(0, 6, 12, 10),
            Padding = new(3),
            MinHeight = 30,
            FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        c.Checked += (_, _) => changed(true);
        c.Unchecked += (_, _) => changed(false);
        return c;
    }

    public static void StyleWindow(Window window)
    {
        window.FontFamily = DesktopDesign.Font;
        window.UseLayoutRounding = true;
        window.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/ChronosWidgets;component/Assets/app.ico"));
        window.Loaded += (_, _) =>
        {
            window.Opacity = 0;
            Fade(window, 1, 320);
            UpdateTitleBar(window, App.CurrentApp.Settings.Dark);
        };
    }

    public static void UpdateTitleBar(Window window, bool dark)
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;
        int value = dark ? 1 : 0;
        try
        {
            DwmSetWindowAttribute(handle, 20, ref value, 4);
        }
        catch
        {
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
    public static void Fade(UIElement element, double value, int ms = 240)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            element.Opacity = value;
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(value, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    public static void Open(string? url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "https" or "http" && u.UserInfo == "")
        {
            try
            {
                Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
            }
            catch
            {
            }
        }
    }

    public static string IconFor(WidgetKind kind) => kind switch
    {
        WidgetKind.NextClass or WidgetKind.Today => "calendar",
        WidgetKind.Device => "nasLocal",
        WidgetKind.Website => "network",
        WidgetKind.Projects => "github",
        WidgetKind.News => "news",
        WidgetKind.Entries => "flow",
        WidgetKind.ClockWeather => "home",
        _ => "backup"
    };
    static readonly Dictionary<string, Geometry> GeometryCache = new();
    public static FrameworkElement Icon(string id, Skin s, double size = 22)
    {
        if (!GeometryCache.TryGetValue(id, out var geometry))
        {
            var group = new GeometryGroup();
            try
            {
                var resource = Application.GetResourceStream(new Uri("pack://application:,,,/ChronosWidgets;component/Assets/" + id + ".svg"));
                if (resource != null)
                {
                    using var stream = resource.Stream;
                    var svg = XDocument.Load(stream);
                    foreach (var e in svg.Root!.Descendants())
                    {
                        string? A(string name) => e.Attribute(name)?.Value;
                        double N(string name) => double.TryParse(A(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;
                        try
                        {
                            if (e.Name.LocalName == "path" && A("d")is string path)
                                group.Children.Add(Geometry.Parse(path));
                            if (e.Name.LocalName == "circle")
                                group.Children.Add(new EllipseGeometry(new Point(N("cx"), N("cy")), N("r"), N("r")));
                            if (e.Name.LocalName == "rect")
                                group.Children.Add(new RectangleGeometry(new Rect(N("x"), N("y"), N("width"), N("height")), N("rx"), N("rx")));
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }

            if (group.Children.Count == 0)
                group.Children.Add(Geometry.Parse("M4,5 L28,5 L28,24 L4,24 Z M10,29 L22,29 M16,24 L16,29"));
            group.Freeze();
            GeometryCache[id] = geometry = group;
        }

        return new Viewbox
        {
            Width = size,
            Height = size,
            Child = new System.Windows.Controls.Canvas
            {
                Width = 32,
                Height = 32,
                Children =
                {
                    new ShapePath
                    {
                        Data = geometry,
                        Stroke = s.Accent,
                        StrokeThickness = 1.6,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round
                    }
                }
            }
        };
    }

    public static void Rule(Panel panel, Skin s) => panel.Children.Add(new Border { Height = 1, Background = s.Line, Margin = new(0, 10, 0, 10) });
    public static void Section(Panel panel, string title, Skin s)
    {
        var t = Text(title, s, 17, true);
        t.Margin = new(0, 12, 0, 12);
        panel.Children.Add(t);
    }

    public static void Pair(Panel panel, string label, string value, Skin s)
    {
        var g = new Grid
        {
            Margin = new(0, 4, 0, 4)
        };
        g.ColumnDefinitions.Add(new() { Width = new GridLength(110) });
        g.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(Text(label, s, 12, false, true));
        var t = Text(value == "" ? "—" : value, s, 13);
        Grid.SetColumn(t, 1);
        g.Children.Add(t);
        panel.Children.Add(g);
    }
}
