using System.Net;
using System.Text.Json.Nodes;

namespace DvpDashboard.Tests.Infrastructure;

public static class Expect
{
    public static async Task Status(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode == expected) return;
        var body = await response.Content.ReadAsStringAsync();
        if (body.Length > 600) body = body[..600] + "…";
        Assert.Fail($"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.PathAndQuery}: " +
            $"mong đợi {(int)expected}, nhận {(int)response.StatusCode}. Body: {body}");
    }

    /// <summary>Lỗi theo contract mục 1: ProblemDetails có status, title và code.</summary>
    public static async Task<JsonObject> Problem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        await Status(response, status);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await Json.ReadObjectAsync(response);
        Assert.Equal(code, (string?)problem["code"]);
        Assert.Equal((int)status, (int?)problem["status"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)problem["title"]), "ProblemDetails phải có title.");
        return problem;
    }

    /// <summary>Phiên đang mở của tài khoản bị khoá: 401 disabled ở mọi API (contract mục 1).</summary>
    public static Task SessionRejected(HttpResponseMessage response) =>
        Problem(response, HttpStatusCode.Unauthorized, "disabled");

    /// <summary>Response có Set-Cookie xoá cookie phiên dvp.auth.</summary>
    public static bool ClearsSessionCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
        && cookies.Any(c => c.StartsWith("dvp.auth=;", StringComparison.Ordinal)
            || (c.StartsWith("dvp.auth=", StringComparison.Ordinal) && c.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase)));

    /// <summary>400 validation có errors.&lt;field&gt; (contract mục 1).</summary>
    public static async Task<JsonObject> ValidationError(HttpResponseMessage response, string field)
    {
        var problem = await Problem(response, HttpStatusCode.BadRequest, "validation");
        var errors = problem["errors"]?.AsObject();
        Assert.True(errors is not null && errors.ContainsKey(field),
            $"Mong đợi errors.{field}, nhận: {problem["errors"]?.ToJsonString() ?? "(không có errors)"}");
        Assert.All(errors[field]!.AsArray(), m => Assert.False(string.IsNullOrWhiteSpace((string?)m)));
        return problem;
    }

    /// <summary>retryAfterSeconds: số nguyên ≥ 1 (contract mục 1).</summary>
    public static int RetryAfterSeconds(JsonObject problem)
    {
        var node = problem["retryAfterSeconds"];
        Assert.True(node is JsonValue, $"Thiếu retryAfterSeconds: {problem.ToJsonString()}");
        Assert.True(node!.AsValue().TryGetValue<int>(out var seconds), $"retryAfterSeconds phải là số nguyên: {node.ToJsonString()}");
        Assert.True(seconds >= 1, $"retryAfterSeconds phải ≥ 1, nhận {seconds}");
        return seconds;
    }
}
