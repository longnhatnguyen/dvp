using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// Một "trình duyệt": giữ cookie như trình duyệt thật, gửi X-XSRF-TOKEN lấy từ cookie XSRF-TOKEN như Angular HttpClient.
/// </summary>
public sealed class ApiSession : IDisposable
{
    private readonly CookieContainer _cookies = new();

    public ApiSession(WebApplicationFactory<Program> factory, string? clientIp = null, bool https = false)
    {
        BaseAddress = new Uri(https ? "https://localhost/" : "http://localhost/");
        var handlers = new List<DelegatingHandler> { new CookieContainerHandler(_cookies) };
        if (clientIp is not null) handlers.Add(new HeaderHandler(ClientIpStartupFilter.Header, clientIp));
        Http = factory.CreateDefaultClient(BaseAddress, handlers.ToArray());
    }

    public Uri BaseAddress { get; }
    public HttpClient Http { get; }

    public string? Cookie(string name) => _cookies.GetCookies(BaseAddress)[name]?.Value;

    public string? XsrfToken => Cookie("XSRF-TOKEN");

    /// <summary>Đặt cookie bằng tay, để giả lập cookie bị sao chép sang máy khác.</summary>
    public void SetCookie(string name, string value) => _cookies.Add(BaseAddress, new Cookie(name, value, "/"));

    public Task<HttpResponseMessage> PostLoginAsync(string userName, string password) =>
        Http.PostAsJsonAsync("/api/auth/login", new { userName, password });

    /// <summary>Đăng nhập rồi gọi <c>me</c>, như giao diện sau khi tải lại trang, để có cookie XSRF-TOKEN của phiên mới.</summary>
    public async Task<JsonObject> LoginAsync(string userName, string password)
    {
        using var response = await PostLoginAsync(userName, password);
        await Expect.Status(response, HttpStatusCode.OK);
        var me = await Json.ReadObjectAsync(response);
        await MeAsync();
        return me;
    }

    public async Task<JsonObject> MeAsync()
    {
        using var response = await Http.GetAsync("/api/auth/me");
        await Expect.Status(response, HttpStatusCode.OK);
        return await Json.ReadObjectAsync(response);
    }

    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url);

    public async Task<JsonObject> GetObjectAsync(string url)
    {
        using var response = await Http.GetAsync(url);
        await Expect.Status(response, HttpStatusCode.OK);
        return await Json.ReadObjectAsync(response);
    }

    public async Task<JsonArray> GetArrayAsync(string url)
    {
        using var response = await Http.GetAsync(url);
        await Expect.Status(response, HttpStatusCode.OK);
        return await Json.ReadArrayAsync(response);
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null, bool withXsrf = true)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (withXsrf && XsrfToken is { } token) request.Headers.Add("X-XSRF-TOKEN", token);
        return Http.SendAsync(request);
    }

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null, bool withXsrf = true) =>
        SendAsync(HttpMethod.Post, url, body, withXsrf);

    public Task<HttpResponseMessage> PutAsync(string url, object body) => SendAsync(HttpMethod.Put, url, body);

    public Task<HttpResponseMessage> DeleteAsync(string url) => SendAsync(HttpMethod.Delete, url);

    public void Dispose() => Http.Dispose();

    private sealed class HeaderHandler(string name, string value) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.Remove(name);
            request.Headers.Add(name, value);
            return base.SendAsync(request, cancellationToken);
        }
    }
}
