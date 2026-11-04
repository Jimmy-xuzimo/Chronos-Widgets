using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ChronosWidgets;
// Opt-in developer smoke run; only permitted with fictional data and an explicit isolated directory.
public static class Diagnostics
{
    public static async Task Run(App app)
    {
        var results = new List<object>();
        var errors = new List<string>();
        var process = Process.GetCurrentProcess();
        var initial = process.TotalProcessorTime;
        var watch = Stopwatch.StartNew();
        try
        {
            foreach (var kind in Enum.GetValues<WidgetKind>())
            {
                var w = new WidgetConfig
                {
                    Kind = kind,
                    Binding = kind == WidgetKind.Device ? "nas-demo" : ""
                };
                if (kind == WidgetKind.Device)
                {
                    await app.Hub.FetchAsync("/api/stats?node=nas-demo");
                    await app.Hub.FetchAsync(DataHub.History("nas-demo", "24h"));
                }

                var detail = new DetailsWindow(app, w);
                detail.Show();
                await Task.Delay(150);
                await detail.ValidateViews();
                detail.UpdateLayout();
                var surface = (FrameworkElement)detail.Content;
                ((System.Windows.Controls.DockPanel)surface).Background = app.Skin.Canvas;
                var target = new RenderTargetBitmap((int)surface.ActualWidth, (int)surface.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                target.Render(surface);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(target));
                using (var output = File.Create(Path.Combine(app.Store.DirectoryPath, "detail-" + kind + ".png")))
                    encoder.Save(output);
                results.Add(new { kind = kind.ToString(), detailLoaded = surface.ActualHeight > 200 });
                detail.Close();
            }

            var widget = app.Windows.Values.First();
            var config = widget.Config;
            bool originalTopmost = config.Topmost;
            config.Topmost = true;
            widget.Apply(true);
            await Task.Delay(100);
            bool topmost = widget.Topmost;
            config.ClickThrough = true;
            widget.Apply(true);
            var handle = new WindowInteropHelper(widget).Handle;
            bool through = (Native.GetWindowLongPtr(handle, -20).ToInt64() & 0x20) != 0;
            app.UnlockAll();
            bool recovered = !config.Locked && !config.ClickThrough;
            config.Topmost = originalTopmost;
            widget.Apply(true);
            results.Add(new { topmost, through, recovered, desktop = widget.DesktopStatus });
            var display = Display.Resolve(config.Monitor);
            var original = (config.X, config.Y);
            config.X = 99999;
            config.Y = 99999;
            widget.Apply();
            Native.GetWindowRect(handle, out var bounds);
            results.Add(new { visibleAfterInvalidPosition = bounds.Left < display.Work.Right && bounds.Top < display.Work.Bottom });
            config.X = original.Item1;
            config.Y = original.Item2;
            widget.Apply();
            await Task.Delay(1000);
            var six = await Sample(6);
            while (app.Settings.Widgets.Count < 20)
            {
                var c = new WidgetConfig
                {
                    Kind = WidgetKind.Device,
                    Binding = "nas-demo",
                    Monitor = config.Monitor,
                    X = 24 + (app.Settings.Widgets.Count % 5) * 24,
                    Y = 24 + (app.Settings.Widgets.Count % 5) * 24
                };
                app.Settings.Widgets.Add(c);
                var window = new WidgetWindow(app, c);
                app.Windows[c.Id] = window;
                DesktopAttachment.Show(window, false);
            }

            app.Hub.Refresh();
            var twenty = await Sample(20);
            results.Add(six);
            results.Add(twenty);
            app.Save();
        }
        catch (Exception e)
        {
            errors.Add(e.GetType().Name + ": " + e.Message);
        }

        process.Refresh();
        var report = new
        {
            version = "1.0.0",
            os = Environment.OSVersion.Version.ToString(),
            durationSeconds = watch.Elapsed.TotalSeconds,
            displays = Display.All().Select(d => new { width = d.Bounds.Width, height = d.Bounds.Height, scale = d.Scale }),
            results,
            errors
        };
        File.WriteAllText(Path.Combine(app.Store.DirectoryPath, "validation.json"), JsonSerializer.Serialize(report, Json.Options));
        app.ExitApp();
        async Task<object> Sample(int count)
        {
            process.Refresh();
            var start = process.TotalProcessorTime;
            var time = Stopwatch.StartNew();
            await Task.Delay(15000);
            process.Refresh();
            return new
            {
                widgets = count,
                seconds = time.Elapsed.TotalSeconds,
                cpuPercentOfMachine = (process.TotalProcessorTime - start).TotalSeconds / time.Elapsed.TotalSeconds / Environment.ProcessorCount * 100,
                workingSetMiB = process.WorkingSet64 / 1048576d,
                privateMiB = process.PrivateMemorySize64 / 1048576d,
                requests = DataHub.Requests(app.Settings.Widgets).Count
            };
        }
    }
}
