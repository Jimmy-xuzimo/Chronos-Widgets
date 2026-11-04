using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace ChronosWidgets;
public sealed class ApiException : Exception
{
    public int Status { get; }

    public ApiException(int status, string message) : base(message)
    {
        Status = status;
    }
}

public sealed class ApiClient : IDisposable
{
    readonly CookieContainer _cookies = new();
    readonly HttpClient _http;
    readonly SemaphoreSlim _limit = new(4);
    readonly SemaphoreSlim _auth = new(1);
    LoginSecret? _secret;
    string _csrf = "";
    long _sessionVersion;
    DateTimeOffset _blocked;
    bool _stopped;
    public string Origin { get; }
    public string Username => _secret?.Username ?? "";
    public Action<LoginSecret>? Persist { get; set; }

    public static string Normalize(string address, bool test = false)
    {
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var u) || !(u.Scheme == "https" || (test && u.Scheme == "http" && u.IsLoopback)) || string.IsNullOrEmpty(u.Host) || !string.IsNullOrEmpty(u.UserInfo) || u.AbsolutePath != "/" || u.Query != "" || u.Fragment != "")
            throw new ArgumentException("请输入 HTTPS 工作台根地址，不含路径、账号或参数");
        return u.GetLeftPart(UriPartial.Authority);
    }

    public ApiClient(string origin, bool test = false, HttpMessageHandler? handler = null)
    {
        Origin = Normalize(origin, test);
        _http = new(handler ?? new HttpClientHandler { CookieContainer = _cookies, UseCookies = true, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(Origin),
            Timeout = TimeSpan.FromSeconds(18)
        };
        _http.DefaultRequestHeaders.Add("User-Agent", "ChronosWidgets/1.0");
    }

    public async Task LoginAsync(string username, string password, CancellationToken token = default)
    {
        await _auth.WaitAsync(token);
        try
        {
            await LoginCore(username, password, token);
        }
        finally
        {
            _auth.Release();
        }
    }

    async Task LoginCore(string username, string password, CancellationToken token)
    {
        _stopped = false;
        _secret = new(Origin, username, password);
        var session = await Send("/api/session", HttpMethod.Get, null, token);
        _csrf = session.S("csrf");
        var login = await Send("/api/login", HttpMethod.Post, new() { ["username"] = username, ["password"] = password }, token);
        _csrf = login.S("csrf");
        Interlocked.Increment(ref _sessionVersion);
        Save();
    }

    public async Task RestoreAsync(LoginSecret secret, CancellationToken token = default)
    {
        _secret = secret;
        _csrf = secret.Csrf;
        if (secret.Cookie != "")
            _cookies.SetCookies(new Uri(Origin), secret.Cookie);
        var session = await Send("/api/session", HttpMethod.Get, null, token);
        _csrf = session.S("csrf");
        if (!session.B("authenticated"))
            await LoginAsync(secret.Username, secret.Password, token);
        else
        {
            Interlocked.Increment(ref _sessionVersion);
            Save();
        }
    }

    void Save()
    {
        if (_secret != null)
            Persist?.Invoke(_secret with { Cookie = _cookies.GetCookieHeader(new Uri(Origin)), Csrf = _csrf });
    }

    public async Task<JsonObject> GetAsync(string path, CancellationToken token = default)
    {
        if (_stopped)
            throw new ApiException(401, "请重新登录");
        long version = _sessionVersion;
        try
        {
            return await Send(path, HttpMethod.Get, null, token);
        }
        catch (ApiException e)when (e.Status == 401)
        {
            await _auth.WaitAsync(token);
            try
            {
                if (_stopped || _secret == null)
                    throw;
                if (version == _sessionVersion)
                {
                    try
                    {
                        await LoginCore(_secret.Username, _secret.Password, token);
                    }
                    catch
                    {
                        _stopped = true;
                        throw;
                    }
                }
            }
            finally
            {
                _auth.Release();
            }

            try
            {
                return await Send(path, HttpMethod.Get, null, token);
            }
            catch (ApiException again)when (again.Status == 401)
            {
                _stopped = true;
                throw;
            }
        }
    }

    public async Task LogoutAsync()
    {
        _stopped = true;
        try
        {
            await Send("/api/logout", HttpMethod.Post, new(), CancellationToken.None);
        }
        catch
        {
        }
        finally
        {
            _secret = null;
            _csrf = "";
        }
    }

    async Task<JsonObject> Send(string path, HttpMethod method, JsonObject? body, CancellationToken token)
    {
        if (!path.StartsWith("/api/", StringComparison.Ordinal) || path.Contains(".."))
            throw new ArgumentException("接口路径无效");
        if (DateTimeOffset.UtcNow < _blocked)
            throw new ApiException(429, "请求已限流，稍后自动重试");
        await _limit.WaitAsync(token);
        try
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Add("Cache-Control", "no-store");
            if (method != HttpMethod.Get)
                request.Headers.Add("X-CSRF-Token", _csrf);
            if (body != null)
                request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if ((int)response.StatusCode == 429)
            {
                _blocked = DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 60, 1, 600));
                throw new ApiException(429, "请求过于频繁，请稍后重试");
            }

            using var stream = await response.Content.ReadAsStreamAsync(token);
            using var memory = new MemoryStream();
            var buffer = new byte[8192];
            int n;
            while ((n = await stream.ReadAsync(buffer, token)) > 0)
            {
                if (memory.Length + n > 4 * 1024 * 1024)
                    throw new ApiException(413, "接口响应过大");
                memory.Write(buffer, 0, n);
            }

            JsonObject parsed;
            try
            {
                parsed = JsonNode.Parse(memory.ToArray()) as JsonObject ?? new();
            }
            catch
            {
                throw new ApiException((int)response.StatusCode, "服务器响应格式不兼容");
            }

            if (!response.IsSuccessStatusCode)
                throw new ApiException((int)response.StatusCode, parsed.S("message", "请求失败，请检查服务端"));
            return parsed;
        }
        finally
        {
            _limit.Release();
        }
    }

    public void Dispose()
    {
        _stopped = true;
        _http.Dispose();
    }
}
