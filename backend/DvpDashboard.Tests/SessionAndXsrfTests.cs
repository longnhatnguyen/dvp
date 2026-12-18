using System.Net;
using System.Text;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc #7 (XSRF), #9 (bắt đổi mật khẩu) và các điểm phiên của contract v1.1 (mục 2, 5).</summary>
public sealed class SessionAndXsrfTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private static string? SetCookie(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(name + "=", StringComparison.Ordinal))
            : null;

    [Fact]
    public async Task Post_without_valid_xsrf_header_is_rejected_and_token_from_me_passes()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);

        using (var missing = await session.PostAsync("/api/auth/logout", withXsrf: false))
            await Expect.Problem(missing, HttpStatusCode.BadRequest, "xsrf_invalid");
        using (var wrong = await session.Http.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout")
               { Headers = { { "X-XSRF-TOKEN", "khong-hop-le" } } }))
            await Expect.Problem(wrong, HttpStatusCode.BadRequest, "xsrf_invalid");
        using (var changeWithoutXsrf = await session.PostAsync("/api/auth/change-password",
                   new { currentPassword = factory.DemoPassword, newPassword = Secrets.NewPassword() }, withXsrf: false))
            await Expect.Problem(changeWithoutXsrf, HttpStatusCode.BadRequest, "xsrf_invalid");

        // Bị từ chối không làm mất phiên.
        await session.GetObjectAsync("/api/meta");

        using (var logout = await session.PostAsync("/api/auth/logout"))
            await Expect.Status(logout, HttpStatusCode.NoContent);
        using var afterLogout = await session.GetAsync("/api/auth/me");
        await Expect.Problem(afterLogout, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    [Fact]
    public async Task Admin_mutations_require_xsrf_header()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Admin, factory.DemoPassword);

        using var post = await session.PostAsync("/api/admin/roles",
            new { name = "Không XSRF", description = "", permissions = new[] { "container.tp_mix.view" } }, withXsrf: false);
        await Expect.Problem(post, HttpStatusCode.BadRequest, "xsrf_invalid");
        using var delete = await session.Http.DeleteAsync("/api/admin/roles/abc");
        await Expect.Problem(delete, HttpStatusCode.BadRequest, "xsrf_invalid");
    }

    [Fact]
    public async Task Session_and_xsrf_cookies_have_contract_attributes()
    {
        using var session = new ApiSession(factory);
        using var login = await session.PostLoginAsync(Demo.NhanSu, factory.DemoPassword);
        await Expect.Status(login, HttpStatusCode.OK);
        using var me = await session.GetAsync("/api/auth/me");
        await Expect.Status(me, HttpStatusCode.OK);

        var auth = SetCookie(login, "dvp.auth")?.ToLowerInvariant();
        Assert.NotNull(auth);
        Assert.Contains("httponly", auth);
        Assert.Contains("samesite=strict", auth);
        // Không có "ghi nhớ đăng nhập": cookie phiên, không có thời hạn lưu trên máy.
        Assert.DoesNotContain("expires=", auth);
        Assert.DoesNotContain("max-age=", auth);

        var xsrf = SetCookie(me, "XSRF-TOKEN")?.ToLowerInvariant();
        Assert.NotNull(xsrf);
        Assert.DoesNotContain("httponly", xsrf);
        Assert.Contains("samesite=strict", xsrf);
        Assert.Contains("path=/", xsrf);

        // me "luôn" đặt lại cookie XSRF-TOKEN.
        using var meAgain = await session.GetAsync("/api/auth/me");
        Assert.NotNull(SetCookie(meAgain, "XSRF-TOKEN"));
    }

    [Fact]
    public async Task Session_cookie_is_secure_over_https_in_development()
    {
        using var session = new ApiSession(factory, https: true);
        using var login = await session.PostLoginAsync(Demo.NhanSu, factory.DemoPassword);
        await Expect.Status(login, HttpStatusCode.OK);

        Assert.Contains("secure", SetCookie(login, "dvp.auth")?.ToLowerInvariant() ?? "");
    }

    [Fact]
    public async Task New_account_must_change_password_before_using_other_apis()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (_, temporary, created) = await admin.CreateUserAsync("kt.moi1", "KTVT", "Kỹ thuật – Cơ giới");

        var user = created["user"]!;
        Assert.Equal("kt.moi1", (string?)user["userName"]);
        Assert.Equal("active", (string?)user["status"]);
        Assert.True((bool)user["mustChangePassword"]!);
        Assert.Null(user["lastLoginAt"]);
        Assert.Equal("KTVT", (string?)user["department"]?["code"]);
        // Mật khẩu tạm: 12 ký tự, có hoa, thường, số và ký tự đặc biệt, không dùng 0 O 1 l I (contract mục 5).
        Assert.Matches("^[A-Za-z0-9@#$%&*!?]{12}$", temporary);
        Assert.Matches("[A-Z]", temporary);
        Assert.Matches("[a-z]", temporary);
        Assert.Matches("[0-9]", temporary);
        Assert.Matches("[@#$%&*!?]", temporary);
        Assert.DoesNotMatch("[0O1lI]", temporary);

        using var session = new ApiSession(factory);
        var me = await session.LoginAsync("kt.moi1", temporary);
        Assert.True((bool)me["mustChangePassword"]!);

        foreach (var url in new[] { "/api/meta", "/api/dashboard/operations", "/api/dashboard/khong-co" })
        {
            using var blocked = await session.GetAsync(url);
            await Expect.Problem(blocked, HttpStatusCode.Forbidden, "must_change_password");
        }

        var newPassword = Secrets.NewPassword();
        using (var change = await session.PostAsync("/api/auth/change-password", new { currentPassword = temporary, newPassword }))
            await Expect.Status(change, HttpStatusCode.NoContent);

        await session.GetObjectAsync("/api/meta");
        await session.GetObjectAsync($"/api/dashboard/operations?{Demo.Nov2026}");
        Assert.False((bool)(await session.MeAsync())["mustChangePassword"]!);

        // Mật khẩu mới dùng được ở phiên mới, mật khẩu tạm thì không.
        using var fresh = new ApiSession(factory);
        Assert.False((bool)(await fresh.LoginAsync("kt.moi1", newPassword))["mustChangePassword"]!);
        using var other = new ApiSession(factory);
        using var old = await other.PostLoginAsync("kt.moi1", temporary);
        await Expect.Problem(old, HttpStatusCode.Unauthorized, "invalid_credentials");
    }

    [Fact]
    public async Task Login_replaces_cookie_of_account_that_must_change_password()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (_, temporary, _) = await admin.CreateUserAsync("tam.thoi2", null, "Khai thác");

        using var browser = new ApiSession(factory);
        await browser.LoginAsync("tam.thoi2", temporary);
        using (var blocked = await browser.GetAsync("/api/meta"))
            await Expect.Problem(blocked, HttpStatusCode.Forbidden, "must_change_password");

        // Trình duyệt còn cookie của tài khoản đang bị bắt đổi mật khẩu; người khác vẫn đăng nhập được.
        using var login = await browser.PostLoginAsync(Demo.Bgd, factory.DemoPassword);
        await Expect.Status(login, HttpStatusCode.OK);
        var me = await Json.ReadObjectAsync(login);
        Assert.Equal(Demo.Bgd, (string?)me["userName"]);
        Assert.False((bool)me["mustChangePassword"]!);

        await browser.GetObjectAsync("/api/meta");
        Assert.Equal(Demo.Bgd, (string?)(await browser.MeAsync())["userName"]);
    }

    public static TheoryData<string, string> NonJsonBodies => new()
    {
        { "text/plain", """{"userName":"bgd","password":"x"}""" },
        { "application/x-www-form-urlencoded", "userName=bgd&password=x" },
    };

    [Theory]
    [MemberData(nameof(NonJsonBodies))]
    public async Task Login_with_non_json_body_returns_415(string mediaType, string body)
    {
        using var session = new ApiSession(factory);
        using var response = await session.Http.PostAsync("/api/auth/login", new StringContent(body, Encoding.UTF8, mediaType));

        await Expect.Problem(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task Login_with_unknown_charset_is_a_client_error_not_500()
    {
        using var session = new ApiSession(factory);
        var content = new StringContent($$"""{"userName":"bgd","password":"{{factory.DemoPassword}}"}""");
        content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse("application/json; charset=bogus");

        using var response = await session.Http.PostAsync("/api/auth/login", content);

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.UnsupportedMediaType, HttpStatusCode.BadRequest });
        await Expect.Problem(response, response.StatusCode,
            response.StatusCode == HttpStatusCode.BadRequest ? "validation" : "unsupported_media_type");
    }

    [Fact]
    public async Task Change_password_with_non_json_body_returns_415()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KhaiThac, factory.DemoPassword);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/change-password")
        {
            Content = new StringContent("currentPassword=a&newPassword=b", Encoding.UTF8, "application/x-www-form-urlencoded"),
        };
        request.Headers.Add("X-XSRF-TOKEN", session.XsrfToken!);

        using var response = await session.Http.SendAsync(request);

        await Expect.Problem(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task Login_with_missing_fields_returns_400_validation()
    {
        using var session = new ApiSession(factory);
        using var response = await session.Http.PostAsync("/api/auth/login", new StringContent("{}", Encoding.UTF8, "application/json"));

        await Expect.Problem(response, HttpStatusCode.BadRequest, "validation");
    }

    public static TheoryData<string, string, string> InvalidPasswordChanges => new()
    {
        { "currentPassword", "sai-mat-khau-99", "MatKhauMoi@2026" },
        { "newPassword", "", "Ab@cd" },             // ngắn hơn 6 ký tự
        { "newPassword", "", "abcdef@gh" },         // không có chữ hoa
        { "newPassword", "", "Abcdefghij" },        // không có ký tự đặc biệt
        { "newPassword", "", "ABCDEFăê" },          // chữ có dấu không tính là ký tự đặc biệt
        { "newPassword", "", "Abc def" },           // khoảng trắng không tính là ký tự đặc biệt
        { "newPassword", "", "Abcdef12" },          // chữ số không tính là ký tự đặc biệt
        { "newPassword", "", "Matkha\u0302\u0301u" }, // dấu tổ hợp (gõ NFD) không tính
        { "newPassword", "", "Abcdef\u200b" },      // ký tự vô hình không tính
        { "newPassword", "", "" },                  // trùng mật khẩu hiện tại (điền ở dưới)
    };

    [Theory]
    [MemberData(nameof(InvalidPasswordChanges))]
    public async Task Invalid_password_change_returns_field_error(string field, string current, string next)
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KhaiThac, factory.DemoPassword);
        current = current == "" ? factory.DemoPassword : current;
        next = next == "" ? factory.DemoPassword : next;

        using var response = await session.PostAsync("/api/auth/change-password", new { currentPassword = current, newPassword = next });

        var problem = await Expect.ValidationError(response, field);
        // Thông báo tiếng Việt, không phải câu mặc định tiếng Anh của Identity.
        var messages = Json.Strings(problem["errors"]![field]);
        Assert.All(messages, m => Assert.DoesNotContain("Password", m, StringComparison.OrdinalIgnoreCase));
    }
}
