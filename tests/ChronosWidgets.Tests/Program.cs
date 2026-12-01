using System.IO;
using ChronosWidgets;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public static class Checks
{
    static int passed;
    static void Check(bool ok, string label)
    {
        if (!ok)
            throw new Exception(label);
        passed++;
        Console.WriteLine("PASS " + label);
    }

    static void Reject(Action f, string label)
    {
        try
        {
            f();
        }
        catch
        {
            Check(true, label);
            return;
        }

        Check(false, label);
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--exit-wait-fixture"))
        {
            Thread.Sleep(1200);
            return 0;
        }

        int result = 1;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var dispatcher = Dispatcher.CurrentDispatcher;
        async Task Execute()
        {
            try
            {
                await RunAll(args);
                result = 0;
            }
            catch (Exception e)
            {
                Console.WriteLine("FAIL " + e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
            }
        }

        _ = Execute();
        Dispatcher.Run();
        return result;
    }

    static async Task RunAll(string[] args)
    {
        var dir = Path.Combine(Path.GetTempPath(), "ChronosWidgets-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            AdaptiveChecks.Run();
            var settings = new AppSettings
            {
                Widgets = new()
                {
                    new()
                    {
                        Kind = WidgetKind.Device,
                        Binding = "private-node",
                        Filter = "private-repo",
                        Title = "private-title",
                        Monitor = "private-monitor",
                        Locked = true,
                        Topmost = true,
                        ClickThrough = true
                    }
                }
            };
            var store = new Storage(dir);
            store.Save(settings);
            var restored = store.Load();
            Check(restored.Widgets[0].Binding == "private-node" && restored.Widgets[0].Topmost && restored.Widgets[0].Locked, "layout roundtrip and independent flags");
            var export = Storage.Export(settings);
            Check(!export.Contains("private-") && !export.Contains("Password"), "layout export strips bindings labels monitors and credentials");
            Check(Storage.Import(export).Widgets.Count == 1, "safe import");
            Reject(() => Storage.Import("{\"SchemaVersion\":3}"), "future schema rejected");
            Reject(() => Storage.Import("{\"Widgets\":null}"), "null list rejected");
            Reject(() => Storage.Import("{\"Widgets\":[null]}"), "null widget rejected");
            var bad = new AppSettings
            {
                Widgets = new()
                {
                    new()
                    {
                        Id = "duplicate"
                    },
                    new()
                    {
                        Id = "duplicate"
                    }
                }
            };
            Reject(bad.Validate, "duplicate IDs rejected");
            bad = new()
            {
                Widgets = new()
                {
                    new()
                    {
                        Width = double.NaN
                    }
                }
            };
            Reject(bad.Validate, "non finite geometry rejected");
            bad = new()
            {
                Widgets = Enumerable.Range(0, 51).Select(_ => new WidgetConfig()).ToList()
            };
            Reject(bad.Validate, "widget count capped");
            var secret = new LoginSecret("https://example.com", "demo-account", "fictional-test-password", "session=fictional", "csrf-fictional");
            store.SaveSecret(secret);
            var bytes = File.ReadAllBytes(Path.Combine(dir, "credentials.dat"));
            Check(!Encoding.UTF8.GetString(bytes).Contains(secret.Password), "DPAPI ciphertext excludes plaintext");
            Check(store.ReadSecret() == secret, "DPAPI current user roundtrip");
            store.ClearSecret();
            Check(store.ReadSecret() == null, "credential removal");
            Check(ApiClient.Normalize("https://example.com/") == "https://example.com", "HTTPS origin normalization");
            foreach (var address in new[]
            {
                "http://example.com",
                "https://user:pass@example.com",
                "https://example.com/path",
                "file:///tmp/a",
                "https://example.com/?token=secret"
            }

            )
                Reject(() => ApiClient.Normalize(address), "unsafe origin rejected");
            var now = ChronosWidgets.Json.Now;
            JsonObject Event(int minutes, int length = 60, bool untimed = false) => new()
            {
                ["start"] = now.AddMinutes(minutes).ToString("O"),
                ["end"] = now.AddMinutes(minutes + length).ToString("O"),
                ["untimed"] = untimed
            };
            var cal = new JsonObject
            {
                ["events"] = new JsonArray(Event(-20), Event(80), Event(5, 60, true))
            };
            var schedule = ChronosWidgets.Json.Schedule(cal, now);
            Check(schedule.Current != null && schedule.Next?.Time("start") == now.AddMinutes(80), "current and next omit untimed");
            Check(ChronosWidgets.Json.Schedule(cal, now.AddDays(1)) == (null, null), "after final course no invented course");
            var cross = new JsonObject
            {
                ["events"] = new JsonArray(Event(-90, 180))
            };
            Check(ChronosWidgets.Json.Schedule(cross, now).Current != null, "cross midnight course uses timestamps");
            cal.Rows("events")[0]["all_day"] = true;
            Check(ChronosWidgets.Json.Schedule(cal, now).Current == null, "all day excluded from countdown");
            var widgets = Enumerable.Range(0, 20).Select(_ => new WidgetConfig { Kind = WidgetKind.Device, Binding = "same-node" }).ToList();
            var jobs = DataHub.Requests(widgets);
            Check(jobs.Count == 2 && jobs["/api/nodes"] == 10, "20 widgets share nodes and history requests");
            widgets.Add(new() { Kind = WidgetKind.Device, Binding = "second-node" });
            Check(DataHub.Requests(widgets).Count == 3, "distinct device histories remain independent");
            foreach (var theme in Themes.All)
                foreach (bool dark in new[]
                {
                    false,
                    true
                }

                )
                {
                    var skin = new Skin(theme.Id, dark);
                    Check(Contrast(skin.Ink.Color, skin.Surface.Color) >= 4.5 && Contrast(skin.Muted.Color, skin.Surface.Color) >= 4.5, "contrast " + theme.Id + " " + dark);
                    var brush = (LinearGradientBrush)skin.Card(100);
                    foreach (var wallpaper in new[] { Colors.White, Colors.Black })
                        Check(brush.GradientStops.All(g => Contrast(skin.Ink.Color, Skin.Mix(wallpaper, g.Color, g.Color.A / 255d)) >= 4.5
                            && Contrast(skin.Muted.Color, Skin.Mix(wallpaper, g.Color, g.Color.A / 255d)) >= 4.5)
                            && skin.Ink.Color.A == 255, "wallpaper readability " + theme.Id + " " + dark);
                }

            await ApiChecks();
            await HubChecks();
            await ShutdownChecks();
            MenuChecks();
            LayoutChecks();
            await DesktopChecks();
            using var hub = new DataHub(() => new());
            await hub.StartAsync(null, true);
            Check(hub.Overview.Rows("nodes").Count == 3, "fictional demo has three arbitrary IDs");
            var savedCalendar = hub.Overview["calendar"]!.DeepClone();
            hub.Overview.Remove("calendar");
            string Visible(FrameworkElement e) => e is TextBlock text ? text.Text : e is Panel panel ? string.Join(" ", panel.Children.OfType<FrameworkElement>().Select(Visible)) : "";
            Check(Visible(WidgetRenderer.Build(new() { Kind = WidgetKind.Today }, hub, new("macaron", true), () =>
            {
            })).Contains("正在读取"), "first missing calendar shows loading rather than no classes");
            hub.Overview["calendar"] = new JsonObject
            {
                ["events"] = new JsonArray(),
                ["sources"] = new JsonArray()
            };
            Check(Visible(WidgetRenderer.Build(new() { Kind = WidgetKind.NextClass }, hub, new("macaron", true), () =>
            {
            })).Contains("尚未配置"), "unconfigured calendar distinguished from no classes");
            hub.Overview["calendar"] = savedCalendar;
            foreach (var kind in Enum.GetValues<WidgetKind>())
                foreach (var size in new[]
                {
                    (240d, 144d),
                    (320d, 224d),
                    (400d, 320d)
                }

                )
                {
                    var config = new WidgetConfig
                    {
                        Kind = kind,
                        Width = size.Item1,
                        Height = size.Item2,
                        Binding = kind == WidgetKind.Device ? "nas-demo" : ""
                    };
                    var element = WidgetRenderer.Build(config, hub, new("macaron", true), () =>
                    {
                    });
                    element.Measure(new(size.Item1 - 36, size.Item2 - 76));
                    element.Arrange(new Rect(0, 0, size.Item1 - 36, size.Item2 - 76));
                    Check(element.DesiredSize.Width <= size.Item1, "render " + kind + " " + size.Item1);
                }

            foreach (var (kind, expected) in new[] { (WidgetKind.News, 9), (WidgetKind.Website, 5), (WidgetKind.Entries, 12) })
            {
                var list = (ScrollViewer)WidgetRenderer.Build(new() { Kind = kind, Width = 240, Height = 144 }, hub,
                    new("macaron", true), () => {});
                list.Measure(new(216, 74));
                list.Arrange(new Rect(0, 0, 216, 74));
                list.UpdateLayout();
                Check(((StackPanel)list.Content).Children.Count == expected, "all rows available for " + kind);
                Check(list.ScrollableHeight > 0, "scrollable extent for " + kind);
                var wheel = new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120)
                {
                    RoutedEvent = UIElement.MouseWheelEvent
                };
                ((StackPanel)list.Content).Children[0].RaiseEvent(wheel);
                list.UpdateLayout();
                Check(wheel.Handled && list.VerticalOffset > 0, "mouse wheel scrolls " + kind);
                list.ScrollToBottom();
                list.UpdateLayout();
                Check(list.VerticalOffset > 0 && list.VerticalOffset == list.ScrollableHeight, "last row reachable for " + kind);
            }

            hub.Clear();
            Check(hub.Overview.Count == 0 && !hub.Connected, "logout clears business memory");
            if (args.Contains("--render"))
                await RenderGallery(Path.GetFullPath("artifacts/previews"));
            Console.WriteLine($"{passed} assertions passed.");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    static async Task ShutdownChecks()
    {
        var start = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(Checks).Assembly.Location);
        start.ArgumentList.Add("--exit-wait-fixture");
        using var child = System.Diagnostics.Process.Start(start)!;
        Check(!await InstanceLifecycle.WaitForExitAsync(new[] { child }, TimeSpan.FromMilliseconds(50)), "shutdown does not report success while target process remains alive");
        Check(await InstanceLifecycle.WaitForExitAsync(new[] { child }, TimeSpan.FromSeconds(5)), "shutdown waits until actual target process exits");
        var peers = InstanceLifecycle.SameExecutablePeers();
        Check(peers.All(p => p.Id != Environment.ProcessId), "shutdown peer discovery excludes the calling helper");
        foreach (var peer in peers)
            peer.Dispose();
    }

    static void MenuChecks()
    {
        foreach (var theme in new[]
        {
            "macaron",
            "industrial"
        }

        )
            foreach (bool dark in new[]
            {
                false,
                true
            }

            )
            {
                var skin = new Skin(theme, dark);
                var menu = Menus.Create(skin);
                var main = (Border)menu.Template.LoadContent();
                Check(main.Background is SolidColorBrush b && b.Color == skin.Surface.Color && b.Color.A == 255, "opaque main menu surface " + theme + " " + dark);
                var style = (Style)menu.Resources[typeof(MenuItem)];
                var template = (ControlTemplate)style.Setters.OfType<Setter>().Single(s => s.Property == Control.TemplateProperty).Value;
                template.Seal();
                var visual = (FrameworkElement)template.LoadContent();
                System.Windows.Controls.Primitives.Popup? popup = null;
                void Find(DependencyObject obj)
                {
                    if (obj is System.Windows.Controls.Primitives.Popup found)
                    {
                        popup = found;
                        return;
                    }

                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
                        Find(VisualTreeHelper.GetChild(obj, i));
                }

                Find(visual);
                Check(popup?.Child is Border nested && nested.Background is SolidColorBrush brush && brush.Color == skin.Surface.Color && brush.Color.A == 255, "submenu owns matching opaque background " + theme + " " + dark);
                var ink = (SolidColorBrush)style.Setters.OfType<Setter>().Single(s => s.Property == Control.ForegroundProperty).Value;
                Check(Contrast(ink.Color, skin.Surface.Color) >= 4.5, "main and nested menu text contrast " + theme + " " + dark);
            }
    }

    static void LayoutChecks()
    {
        var display = new Display("screen", "Fixture", new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1);
        var six = Enumerable.Range(0, 6).Select(_ => new WidgetConfig { Monitor = "screen" }).ToList();
        var vertical = LayoutEngine.Arrange(six, new[] { display });
        Check(vertical.Success && vertical.Widgets[0].X == vertical.Widgets[1].X && vertical.Widgets[1].Y > vertical.Widgets[0].Y, "automatic layout fills downward in the rightmost column first");
        Check(vertical.Widgets[4].X < vertical.Widgets[3].X && vertical.Widgets[4].Y == LayoutEngine.Margin, "next column starts to the left after vertical space is filled");
        var fixedWidget = new WidgetConfig
        {
            Monitor = "screen",
            X = 24,
            Y = 24,
            Locked = true,
            Binding = "fixed-device"
        };
        var widgets = Enumerable.Range(0, 20).Select(i => new WidgetConfig { Monitor = "screen", Kind = WidgetKind.Device, Binding = "device-" + i, Width = i % 3 == 0 ? 400 : 320, Height = i % 3 == 0 ? 320 : 224, Dark = i % 2 == 0 ? true : null }).ToList();
        widgets.Insert(0, fixedWidget);
        var result = LayoutEngine.Arrange(widgets, new[] { display });
        Check(result.Success, "mixed-size layout fits around a locked widget");
        var arranged = result.Widgets;
        Check(arranged[0].X == 24 && arranged[0].Y == 24 && arranged[0].Locked, "locked layout obstacle remains fixed");
        Check(widgets.Skip(1).All(w => w.X == 24 && w.Y == 24), "arrangement is planned without mutating input");
        Check(arranged.Select(w => w.Binding).SequenceEqual(widgets.Select(w => w.Binding)) && arranged.Select(w => w.Dark).SequenceEqual(widgets.Select(w => w.Dark)), "arrangement preserves bindings order and appearance");
        Check(arranged.All(w => w.X >= 0 && w.Y >= 0 && w.X + w.Width <= 1920 && w.Y + w.Height <= 1040), "arrangement stays in work area");
        Check(!arranged.Select((a, i) => (a, i)).Any(pair => arranged.Skip(pair.i + 1).Any(b => new Rect(pair.a.X, pair.a.Y, pair.a.Width, pair.a.Height).IntersectsWith(new Rect(b.X, b.Y, b.Width, b.Height)))), "arranged widgets never overlap");
        var tiny = new Display("tiny", "Tiny", new Rect(0, 0, 300, 200), new Rect(0, 0, 300, 200), 1);
        Check(!LayoutEngine.Arrange(widgets, new[] { tiny }).Success, "insufficient workspace rejects arrangement instead of overlapping");
        var second = new Display("negative", "Second", new Rect(-1920, 0, 1920, 1080), new Rect(-1920, 0, 1920, 1040), 1.5);
        var pairWidgets = new[]
        {
            new WidgetConfig
            {
                Monitor = "screen"
            },
            new WidgetConfig
            {
                Monitor = "negative"
            }
        };
        var multiple = LayoutEngine.Arrange(pairWidgets, new[] { display, second });
        Check(multiple.Success && multiple.Widgets[1].Monitor == "negative" && multiple.Widgets[1].X + multiple.Widgets[1].Width <= 1280, "multiple displays retain identity and logical coordinates");
        var anchor = new WidgetConfig
        {
            Id = "anchor",
            Monitor = "screen",
            X = 500,
            Y = 100
        };
        var drag = new WidgetConfig
        {
            Monitor = "screen",
            X = 174,
            Y = 104
        };
        var snap = LayoutEngine.Snap(drag, new[] { anchor }, 1920, 1040, false);
        Check(snap.Position.X == 168 && snap.Position.Y == 100, "drag magnet aligns neighbor with 12 DIP gap");
        drag.X = 1595;
        drag.Y = 800;
        snap = LayoutEngine.Snap(drag, new[] { anchor }, 1920, 1040, false);
        Check(snap.Position.X == 1600, "drag magnet snaps to screen edge");
        drag.X = 997;
        drag.Y = 697;
        snap = LayoutEngine.Snap(drag, Array.Empty<WidgetConfig>(), 1920, 1040, false);
        Check(snap.Position.X == 997 && snap.Position.Y == 697, "free drag avoids forcing grid before release");
        snap = LayoutEngine.Snap(drag, Array.Empty<WidgetConfig>(), 1920, 1040, true);
        Check(snap.Position.X % 12 == 0 && snap.Position.Y % 12 == 0, "release snaps to DIP grid");
        var config = new AppSettings
        {
            FollowSystemAppearance = true,
            Widgets = new()
            {
                new()
                {
                    Dark = false
                }
            }
        };
        var roundtrip = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(System.Text.Json.JsonSerializer.Serialize(config, ChronosWidgets.Json.Options), ChronosWidgets.Json.Options)!;
        Check(roundtrip.FollowSystemAppearance && roundtrip.Widgets[0].Dark == false, "system mode and per-widget light override persist");
    }

    static async Task DesktopChecks()
    {
        var window = new Window
        {
            Title = "Chronos rendering regression check",
            Width = 240,
            Height = 144,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = new Border
            {
                Background = Brushes.DimGray,
                Child = new TextBlock
                {
                    Text = "Chronos · graphics check",
                    Foreground = Brushes.White,
                    Margin = new(16)
                }
            }
        };
        DesktopAttachment? attachment = null;
        try
        {
            DesktopAttachment.Show(window, false);
            attachment = new(window);
            attachment.Initialize();
            attachment.Apply(false, false);
            var display = Display.All().First();
            attachment.Place(new() { Monitor = display.Id, Width = 240, Height = 144 });
            await Task.Delay(60);
            var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            var desktop = DesktopAttachment.FindDesktop();
            Check((Native.GetWindowLongPtr(handle, -16).ToInt64() & 0x40000000L) == 0 &&
                (desktop == IntPtr.Zero || Native.GetWindow(handle, 4) != desktop), "widget remains independent of Explorer ownership");
            Check(Native.IsWindowVisible(handle), "compatibility surface remains a visible native window");
            attachment.Apply(true, true);
            Check(window.Topmost && (Native.GetWindowLongPtr(handle, -20).ToInt64() & 0x20) != 0, "compatibility surface supports topmost and click through");
            attachment.Apply(false, false);
            Check(!window.Topmost && (Native.GetWindowLongPtr(handle, -20).ToInt64() & 0x20) == 0, "desktop companion restores normal layer and mouse interaction");
        }
        finally
        {
            attachment?.Detach();
            window.Close();
        }
    }

    static double Contrast(Color a, Color b)
    {
        double L(Color c)
        {
            double V(byte x)
            {
                double d = x / 255d;
                return d <= .04045 ? d / 12.92 : Math.Pow((d + .055) / 1.055, 2.4);
            }

            return .2126 * V(c.R) + .7152 * V(c.G) + .0722 * V(c.B);
        }

        return (Math.Max(L(a), L(b)) + .05) / (Math.Min(L(a), L(b)) + .05);
    }

    static async Task ApiChecks()
    {
        int sessions = 0, logins = 0, gets = 0;
        bool authorized = false, csrf = false;
        using var api = new ApiClient("https://example.com", handler: new Handler(async request =>
        {
            await Task.Delay(8);
            string path = request.RequestUri!.AbsolutePath;
            if (path == "/api/session")
            {
                sessions++;
                return Response(200, "{\"csrf\":\"test-csrf\"}");
            }

            if (path == "/api/login")
            {
                logins++;
                csrf = request.Headers.GetValues("X-CSRF-Token").Single() == "test-csrf";
                authorized = true;
                return Response(200, "{\"csrf\":\"authenticated-csrf\"}");
            }

            gets++;
            return Response(authorized ? 200 : 401, authorized ? "{\"items\":[]}" : "{\"message\":\"expired\"}");
        }));
        await api.LoginAsync("fictional-user", "fictional-password");
        Check(csrf && logins == 1, "CSRF preflight before login");
        authorized = false;
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => api.GetAsync("/api/nodes")));
        Check(logins == 2, "simultaneous 401s reauthenticate once");
        Check(gets >= 6, "shared authentication retry completes");
        int count = 0;
        using var limited = new ApiClient("https://example.com", handler: new Handler(_ =>
        {
            count++;
            return Task.FromResult(Response(429, "{}"));
        }));
        for (int i = 0; i < 2; i++)
        {
            try
            {
                await limited.GetAsync("/api/nodes");
            }
            catch (ApiException e)
            {
                Check(e.Status == 429, "rate limit surfaced");
            }
        }

        Check(count == 1, "rate limit blocks repeated network attempts");
        using var huge = new ApiClient("https://example.com", handler: new Handler(_ => Task.FromResult(Response(200, "{\"value\":\"" + new string ('x', 4 * 1024 * 1024) + "\"}"))));
        try
        {
            await huge.GetAsync("/api/nodes");
            Check(false, "oversize accepted");
        }
        catch (ApiException e)
        {
            Check(e.Status == 413, "response size capped");
        }

        int invalidLogins = 0;
        using var failed = new ApiClient("https://example.com", handler: new Handler(r =>
        {
            if (r.RequestUri!.AbsolutePath == "/api/login")
                invalidLogins++;
            return Task.FromResult(Response(r.RequestUri.AbsolutePath == "/api/session" ? 200 : 401, "{\"csrf\":\"test\"}"));
        }));
        for (int i = 0; i < 2; i++)
        {
            try
            {
                await failed.GetAsync("/api/nodes");
            }
            catch (ApiException)
            {
            }
        }

        Check(invalidLogins == 0, "unauthenticated client never invents credentials");
        // Real loopback transport checks CookieContainer independently of the fake handler.
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var server = new HttpListener();
        server.Prefixes.Add($"http://127.0.0.1:{port}/");
        server.Start();
        bool cookieSeen = false;
        var serving = Task.Run(async () =>
        {
            for (int i = 0; i < 3; i++)
            {
                var context = await server.GetContextAsync();
                string path = context.Request.Url!.AbsolutePath;
                string value = "{}";
                if (path == "/api/session")
                {
                    context.Response.SetCookie(new Cookie("session", "fake-cookie", "/"));
                    value = "{\"csrf\":\"cookie-csrf\"}";
                }
                else if (path == "/api/login")
                {
                    cookieSeen = context.Request.Cookies["session"]?.Value == "fake-cookie" && context.Request.Headers["X-CSRF-Token"] == "cookie-csrf";
                    value = "{\"csrf\":\"logged-in\"}";
                }
                else
                    value = "{\"items\":[]}";
                var data = Encoding.UTF8.GetBytes(value);
                context.Response.ContentType = "application/json";
                await context.Response.OutputStream.WriteAsync(data);
                context.Response.Close();
            }
        });
        using var transport = new ApiClient($"http://127.0.0.1:{port}", test: true);
        await transport.LoginAsync("fictional-user", "fictional-password");
        await transport.GetAsync("/api/nodes");
        await serving;
        Check(cookieSeen, "real transport preserves session cookie and CSRF");
        server.Stop();
    }

    static HttpResponseMessage Response(int code, string body) => new((HttpStatusCode)code)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };
    static async Task HubChecks()
    {
        bool fail = false;
        var current = new AppSettings();
        using var api = new ApiClient("https://example.com", handler: new Handler(r => Task.FromResult(fail ? Response(503, "{}") : Response(200, DemoData.Get(r.RequestUri!.PathAndQuery).ToJsonString()))));
        using var hub = new DataHub(() => current);
        await hub.StartAsync(api, false);
        await hub.FetchAsync("/api/calendar");
        var before = hub.Overview.Obj("calendar").ToJsonString();
        fail = true;
        await hub.FetchAsync("/api/calendar");
        Check(hub.Overview.Obj("calendar").ToJsonString() == before && hub.Errors.ContainsKey("/api/calendar"), "failed sync retains business data and marks source error");
        Check(hub.Provenance(new() { Kind = WidgetKind.NextClass }).Contains("同步失败"), "course sync failure never presented as empty success");
        hub.Watch("/api/weather", 300);
        hub.Watch("/api/weather", 300);
        hub.Unwatch("/api/weather");
        Check(hub.PlannedRequests().ContainsKey("/api/weather"), "closing one detail keeps another subscription");
        hub.Unwatch("/api/weather");
        Check(!hub.PlannedRequests().ContainsKey("/api/weather"), "final detail releases subscription");
        hub.Clear();
        Check(hub.Cached("/api/calendar").Count == 0 && hub.Errors.Count == 0, "account switch discards old cache and failures");
    }

    sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> action) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => action(request);
    }

    static async Task RenderGallery(string directory)
    {
        Directory.CreateDirectory(directory);
        using var hub = new DataHub(() => new());
        await hub.StartAsync(null, true);
        await hub.FetchAsync(DataHub.History("nas-demo", "24h"));
        foreach (bool dark in new[]
        {
            false,
            true
        }

        )
        {
            var skin = new Skin("macaron", dark);
            var grid = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 3,
                Background = new LinearGradientBrush(skin.Canvas.Color, Skin.Mix(skin.Canvas.Color, UI.Color(skin.Palette.G2), dark ? .15 : .45), 45),
                Width = 1060
            };
            foreach (var kind in Enum.GetValues<WidgetKind>())
            {
                var w = new WidgetConfig
                {
                    Kind = kind,
                    Binding = kind == WidgetKind.Device ? "nas-demo" : "",
                    Width = 320,
                    Height = 224
                };
                var content = new Grid();
                content.RowDefinitions.Add(new() { Height = new GridLength(28) });
                content.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
                content.RowDefinitions.Add(new() { Height = new GridLength(16) });
                var header = new StackPanel
                {
                    Orientation = Orientation.Horizontal
                };
                header.Children.Add(UI.Icon(UI.IconFor(kind), skin, 17));
                var label = UI.Text(WidgetRenderer.Title(w, hub), skin, 13, true);
                label.Margin = new(8, 0, 0, 0);
                header.Children.Add(label);
                content.Children.Add(header);
                var body = WidgetRenderer.Build(w, hub, skin, () =>
                {
                });
                Grid.SetRow(body, 1);
                content.Children.Add(body);
                var footer = UI.Caption("虚构演示数据", skin);
                Grid.SetRow(footer, 2);
                content.Children.Add(footer);
                var card = UI.Panel(content, skin);
                card.Width = 328;
                card.Height = 224;
                card.Background = skin.Card(25);
                card.Margin = new(12);
                grid.Children.Add(card);
            }

            grid.Measure(new(1060, 744));
            grid.Arrange(new Rect(0, 0, 1060, 744));
            grid.UpdateLayout();
            var bitmap = new RenderTargetBitmap(1060, 744, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(grid);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(directory, dark ? "widgets-dark.png" : "widgets-light.png"));
            encoder.Save(file);
        }
    }
}
