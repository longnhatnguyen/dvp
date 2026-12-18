using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc #1: mọi /api/* trừ login đều cần đăng nhập (contract mục 1).</summary>
public sealed class AnonymousAccessTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    public static TheoryData<string, string> ProtectedEndpoints => new()
    {
        { "GET", "/api/meta" },
        { "GET", "/api/dashboard/overview" },
        { "GET", "/api/dashboard/throughput" },
        { "GET", "/api/dashboard/operations" },
        { "GET", "/api/dashboard/workforce" },
        { "GET", "/api/dashboard/finance" },
        // Contract mục 8: 401 đứng trước 404, kể cả với tab không tồn tại.
        { "GET", "/api/dashboard/khong-co" },
        { "GET", "/api/auth/me" },
        // Phiên hết hạn phải nhận 401, không phải 400 xsrf_invalid.
        { "POST", "/api/auth/logout" },
        { "POST", "/api/auth/change-password" },
        { "GET", "/api/admin/departments" },
        { "GET", "/api/admin/users" },
        { "POST", "/api/admin/users" },
        { "PUT", "/api/admin/users/abc" },
        { "POST", "/api/admin/users/abc/reset-password" },
        { "POST", "/api/admin/users/abc/disable" },
        { "POST", "/api/admin/users/abc/enable" },
        { "GET", "/api/admin/permissions" },
        { "GET", "/api/admin/roles" },
        { "POST", "/api/admin/roles" },
        { "PUT", "/api/admin/roles/abc" },
        { "DELETE", "/api/admin/roles/abc" },
        { "GET", "/api/admin/audit" },
        // v1.16 mục 18.
        { "GET", "/api/admin/settings" },
        { "PUT", "/api/admin/settings" },
        { "GET", "/api/admin/login-history" },
        { "GET", "/api/me/login-history" },
        { "POST", "/api/admin/departments" },
        { "PUT", "/api/admin/departments/KTB" },
        { "GET", "/api/admin/positions" },
        { "POST", "/api/admin/positions" },
        { "PUT", "/api/admin/positions/NV" },
        { "GET", "/api/admin/groups" },
        { "POST", "/api/admin/groups" },
        { "PUT", "/api/admin/groups/abc" },
        { "DELETE", "/api/admin/groups/abc" },
    };

    [Theory]
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task Anonymous_request_returns_401_unauthenticated(string method, string url)
    {
        using var session = new ApiSession(factory);
        using var response = await session.SendAsync(new HttpMethod(method), url,
            method is "POST" or "PUT" ? new { } : null, withXsrf: false);

        await Expect.Problem(response, HttpStatusCode.Unauthorized, "unauthenticated");
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Login_is_reachable_without_session()
    {
        using var session = new ApiSession(factory);
        using var response = await session.PostLoginAsync(Demo.Bgd, "sai-mat-khau-1");

        await Expect.Problem(response, HttpStatusCode.Unauthorized, "invalid_credentials");
    }
}
