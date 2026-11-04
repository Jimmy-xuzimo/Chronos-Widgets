using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace ChronosWidgets;
public sealed class DataHub : IDisposable
{
    readonly Func<AppSettings> _settings;
    readonly DispatcherTimer _timer = new()
    {
        Interval = TimeSpan.FromSeconds(1)
    };
    readonly Dictionary<string, DateTimeOffset> _due = new();
    readonly HashSet<string> _inflight = new();
    readonly Dictionary<string, JsonObject> _cache = new();
    readonly Dictionary<string, int> _failures = new();
    readonly Dictionary<string, (int Seconds, int Count)> _details = new();
    CancellationTokenSource _lifetime = new();
    int _generation;
    public JsonObject Overview { get; private set; } = new();
    public Dictionary<string, string> Errors { get; } = new();
    public ApiClient? Client { get; private set; }
    public bool Demo { get; private set; }
    public bool Connected => Demo || Client != null;
    public bool Paused { get; set; }
    public bool ConsumersVisible { get; set; } = true;
    public string Status { get; private set; } = "尚未连接工作台";

    public string Provenance(WidgetConfig widget)
    {
        if (Demo)
            return "虚构演示数据";
        if (!Connected)
            return "请在管理器中连接工作台";
        if (Overview.Count == 0 && Errors.ContainsKey("/api/overview"))
            return "读取失败 · 尚无可显示数据";
        if (ErrorFor(widget) != "")
            return "同步失败 · 保留上次内容";
        if (widget.Kind == WidgetKind.Device)
        {
            var node = Overview.Rows("nodes").FirstOrDefault(n => n.S("id") == widget.Binding);
            return node == null ? "设备未绑定或不存在" : (node.S("status") == "online" ? "更新 " : "离线 · 最后更新 ") + Json.Updated(node.N("updated"));
        }

        if (widget.Kind is WidgetKind.NextClass or WidgetKind.Today)
        {
            var sources = Overview.Obj("calendar").Rows("sources");
            if (sources.Count == 0)
                return "尚未配置课表或等待同步";
            return (sources.Any(s => s.S("status") != "ok") ? "同步异常 · 上次更新 " : "更新 ") + Json.Updated(sources.Min(s => s.N("updated")));
        }

        string key = widget.Kind switch
        {
            WidgetKind.Projects => "github",
            WidgetKind.News => "news",
            WidgetKind.ClockWeather => "weather",
            _ => ""
        };
        if (key != "")
        {
            var source = Overview.Obj(key);
            return (source.S("status") == "ok" ? "更新 " : "来源异常 · 上次更新 ") + Json.Updated(source.N("updated"));
        }

        if (widget.Kind == WidgetKind.Website && Overview.Obj("services").Rows("items").Any(s => s.S("status") != "ok"))
            return "探测来源异常 · 显示缓存";
        return Status;
    }

    public event Action<string>? Changed;
    public event Action? Clock;
    public event Action? AuthenticationLost;
    public DataHub(Func<AppSettings> settings)
    {
        _settings = settings;
        _timer.Tick += (_, _) =>
        {
            Clock?.Invoke();
            if (Connected && !Paused && ConsumersVisible)
                Pump();
        };
        _timer.Start();
    }

    public async Task StartAsync(ApiClient? client, bool demo)
    {
        Clear();
        Client = client;
        Demo = demo;
        Status = demo ? "虚构演示 · 未连接真实服务器" : "已连接";
        await FetchAsync("/api/overview", true);
        _due.Clear();
    }

    public void Clear(bool disposeClient = true)
    {
        _generation++;
        _lifetime.Cancel();
        _lifetime.Dispose();
        _lifetime = new();
        if (disposeClient)
            Client?.Dispose();
        Client = null;
        Demo = false;
        Overview = new();
        _cache.Clear();
        _inflight.Clear();
        _due.Clear();
        Errors.Clear();
        _failures.Clear();
        _details.Clear();
        Status = "尚未连接工作台";
        Changed?.Invoke("all");
    }

    public static Dictionary<string, int> Requests(IEnumerable<WidgetConfig> widgets)
    {
        var jobs = new Dictionary<string, int>();
        foreach (var w in widgets)
        {
            switch (w.Kind)
            {
                case WidgetKind.NextClass:
                case WidgetKind.Today:
                    jobs["/api/calendar"] = 60;
                    break;
                case WidgetKind.Device:
                    jobs["/api/nodes"] = 10;
                    if (w.Binding != "" && w.Width >= 280 && w.Height >= 180)
                        jobs[History(w.Binding, "24h")] = 60;
                    break;
                case WidgetKind.Website:
                    jobs["/api/services"] = 60;
                    break;
                case WidgetKind.Projects:
                    jobs["/api/github"] = 300;
                    break;
                case WidgetKind.News:
                    jobs["/api/news"] = 300;
                    break;
                case WidgetKind.Entries:
                    jobs["/api/overview"] = 300;
                    break;
                case WidgetKind.ClockWeather:
                    jobs["/api/weather"] = 300;
                    break;
                case WidgetKind.Alerts:
                    jobs["/api/alerts"] = 60;
                    break;
            }
        }

        return jobs;
    }

    public Dictionary<string, int> PlannedRequests()
    {
        var jobs = Requests(_settings().Widgets);
        foreach (var item in _details)
            jobs[item.Key] = jobs.TryGetValue(item.Key, out var existing) ? Math.Min(existing, item.Value.Seconds) : item.Value.Seconds;
        return jobs;
    }

    void Pump()
    {
        foreach (var(path, seconds)in PlannedRequests())
        {
            if (!_inflight.Contains(path) && (!_due.TryGetValue(path, out var due) || DateTimeOffset.UtcNow >= due))
            {
                _due[path] = DateTimeOffset.UtcNow.AddSeconds(seconds * (_settings().PowerSaving ? 2 : 1));
                _ = FetchAsync(path);
            }
        }
    }

    public void Watch(string path, int seconds)
    {
        _details[path] = _details.TryGetValue(path, out var old) ? (Math.Min(seconds, old.Seconds), old.Count + 1) : (seconds, 1);
        if (!_due.ContainsKey(path))
        {
            _due[path] = DateTimeOffset.UtcNow.AddSeconds(seconds);
            if (Connected)
                _ = FetchAsync(path);
        }
    }

    public void Unwatch(string path)
    {
        if (_details.TryGetValue(path, out var old))
        {
            if (old.Count <= 1)
                _details.Remove(path);
            else
                _details[path] = (old.Seconds, old.Count - 1);
        }
    }

    public static string History(string node, string range) => "/api/history?range=" + range + "&node=" + Uri.EscapeDataString(node);
    public JsonObject Cached(string path) => _cache.TryGetValue(path, out var v) ? v : new();
    public async Task<JsonObject> FetchAsync(string path, bool force = false)
    {
        if (!Connected || _inflight.Contains(path))
            return Cached(path);
        _inflight.Add(path);
        int ticket = _generation;
        try
        {
            var value = Demo ? DemoData.Get(path) : await Client!.GetAsync(path, _lifetime.Token);
            if (ticket != _generation)
                return new();
            _cache[path] = value;
            Errors.Remove(path);
            _failures.Remove(path);
            Apply(path, value);
            Status = Demo ? "虚构演示 · 未连接真实服务器" : "已连接 · " + DateTime.Now.ToString("HH:mm:ss");
            _ = _timer.Dispatcher.InvokeAsync(() =>
            {
                if (ticket == _generation)
                    Changed?.Invoke(path);
            });
            return value;
        }
        catch (OperationCanceledException)
        {
            return Cached(path);
        }
        catch (ApiException e)when (e.Status == 401)
        {
            if (ticket == _generation)
            {
                Clear();
                Status = "登录已失效，请重新登录";
                AuthenticationLost?.Invoke();
                Changed?.Invoke("all");
            }

            return new();
        }
        catch (Exception e)
        {
            if (ticket != _generation)
                return new();
            int count = _failures.GetValueOrDefault(path) + 1;
            _failures[path] = count;
            _due[path] = DateTimeOffset.UtcNow.AddSeconds(Math.Min(120, 5 * Math.Pow(2, Math.Min(count - 1, 5))));
            Errors[path] = e is ApiException a ? a.Message : "网络异常，保留上次读取的内容";
            Status = "部分数据同步异常";
            Changed?.Invoke(path);
            return Cached(path);
        }
        finally
        {
            if (ticket == _generation)
                _inflight.Remove(path);
        }
    }

    void Apply(string path, JsonObject value)
    {
        if (path == "/api/overview")
        {
            Overview = (JsonObject)value.DeepClone();
            return;
        }

        string? key = path switch
        {
            "/api/nodes" => "nodes",
            "/api/calendar" => "calendar",
            "/api/services" => "services",
            "/api/github" => "github",
            "/api/news" => "news",
            "/api/weather" => "weather",
            "/api/alerts" => "alerts",
            _ => null
        };
        if (key != null)
        {
            var next = (JsonObject)Overview.DeepClone();
            next[key] = (path is "/api/nodes" or "/api/alerts" ? value["items"] : value)?.DeepClone();
            Overview = next;
        }
    }

    public string ErrorFor(WidgetConfig w)
    {
        var path = w.Kind switch
        {
            WidgetKind.NextClass or WidgetKind.Today => "/api/calendar",
            WidgetKind.Device => "/api/nodes",
            WidgetKind.Website => "/api/services",
            WidgetKind.Projects => "/api/github",
            WidgetKind.News => "/api/news",
            WidgetKind.ClockWeather => "/api/weather",
            WidgetKind.Alerts => "/api/alerts",
            _ => "/api/overview"
        };
        return Errors.GetValueOrDefault(path, "");
    }

    public bool Relevant(WidgetConfig w, string path) => path is "all" or "/api/overview" || Requests(new[] { w }).ContainsKey(path);
    public void Refresh()
    {
        _due.Clear();
        if (Connected)
        {
            _ = FetchAsync("/api/overview", true);
            Pump();
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _lifetime.Cancel();
        Client?.Dispose();
    }
}
