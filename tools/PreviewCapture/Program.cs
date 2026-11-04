using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChronosWidgets;

// Render the current WPF visual tree with fictional in-memory data.
// No screen capture, production login, disk settings, or desktop attachment.
internal static class PreviewCapture
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Pass an explicit output directory.");
        var output = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(output);
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            using var hub = new DataHub(() => app.Settings);
            typeof(App).GetProperty(nameof(App.Hub))!.SetValue(app, hub);
            app.Settings.PowerSaving = true;
            app.Settings.Widgets = [
                new() { Kind = WidgetKind.ClockWeather },
                new() { Kind = WidgetKind.NextClass },
                new() { Kind = WidgetKind.Website },
                new() { Kind = WidgetKind.Device, Binding = "server" },
                new() { Kind = WidgetKind.Device, Binding = "nas-demo" },
                new() { Kind = WidgetKind.News }
            ];
            await hub.StartAsync(null, true);
            foreach (var node in new[] { "server", "nas-demo" })
                await hub.FetchAsync(DataHub.History(node, "24h"));
            foreach (var (theme, dark, name) in new[] {
                ("macaron", false, "widgets-light.png"),
                ("macaron", true, "widgets-dark.png"),
                ("industrial", true, "widgets-industrial.png") })
            {
                app.Settings.Theme = theme;
                app.Settings.Dark = dark;
                var scene = new DrawingVisual();
                using (var dc = scene.RenderOpen())
                {
                    var bg = new LinearGradientBrush(UI.Color(dark ? "#162630" : "#DDECE5"), UI.Color(dark ? "#292039" : "#EBE0F0"), 30);
                    if (theme == "industrial") bg = new(UI.Color("#252925"), UI.Color("#35302A"), 30);
                    dc.DrawRectangle(bg, null, new Rect(0, 0, 1184, 584));
                    for (int i = 0; i < app.Settings.Widgets.Count; i++)
                    {
                        var config = app.Settings.Widgets[i];
                        config.Width = 368; config.Height = 264;
                        var widget = new WidgetWindow(app, config);
                        foreach (var method in new[] { "ApplySkin", "Render" })
                            typeof(WidgetWindow).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)!.Invoke(widget, null);
                        var visual = (FrameworkElement)widget.Content;
                        visual.Measure(new Size(368, 264));
                        visual.Arrange(new Rect(0, 0, 368, 264));
                        visual.UpdateLayout();
                        var tile = new RenderTargetBitmap(552, 396, 144, 144, PixelFormats.Pbgra32);
                        tile.Render(visual);
                        dc.PushTransform(new TranslateTransform(24 + i % 3 * 384, 20 + i / 3 * 280));
                        dc.DrawImage(tile, new Rect(0, 0, 368, 264));
                        dc.Pop();
                        widget.Destroy();
                    }
                }
                var bitmap = new RenderTargetBitmap(1776, 876, 144, 144, PixelFormats.Pbgra32);
                bitmap.Render(scene);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = File.Create(Path.Combine(output, name));
                encoder.Save(stream);
            }
            app.Shutdown();
        };
        app.Run();
    }
}
