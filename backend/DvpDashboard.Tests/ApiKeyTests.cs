using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Khoá sinh ngẫu nhiên mỗi lần chạy; cấu hình chỉ chứa SHA-256 của khoá (contract v1.18 mục 19).</summary>
public static class TestApiKeys
{
    public const string AllowedIp = "10.20.30.40";
    public const string DisabledUser = "apikey.bikhoa";

    public static readonly string Main = New();
    public static readonly string Expired = New();
    public static readonly string IpBound = New();
    public static readonly string Disabled = New();
    public static readonly string Missing = New();
    public static readonly string Bgd = New();

    private static string New() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    /// <summary>Mảng ApiKeys dạng cấu hình phẳng (giống <c>dotnet user-secrets set "ApiKeys:0:Name" ...</c>).</summary>
    public static Dictionary<string, string> Settings(params (string Name, string Key, string UserName, string? Ip, string? ExpiresAt)[] keys)
    {
        var settings = new Dictionary<string, string>();
        for (var i = 0; i < keys.Length; i++)
        {
            settings[$"ApiKeys:{i}:Name"] = keys[i].Name;
            settings[$"ApiKeys:{i}:KeyHash"] = Hash(keys[i].Key);
            settings[$"ApiKeys:{i}:UserName"] = keys[i].UserName;
            if (keys[i].Ip is { } ip) settings[$"ApiKeys:{i}:AllowedIps:0"] = ip;
            if (keys[i].ExpiresAt is { } expires) settings[$"ApiKeys:{i}:ExpiresAt"] = expires;
        }
        return settings;
    }

    public static Dictionary<string, string> All() => Settings(
        ("chinh", Main, Demo.Admin, null, null),
        ("het-han", Expired, Demo.Admin, null, "2020-01-01"),
        ("gioi-han-ip", IpBound, Demo.Admin, AllowedIp, null),
        ("tk-bi-khoa", Disabled, DisabledUser, null, null),
        ("tk-khong-co", Missing, "khong.ton.tai.apikey", null, null),
        ("khoa-bgd", Bgd, Demo.Bgd, null, null));

    /// <summary>Client không giữ cookie, gửi X-Api-Key ở mọi request.</summary>
    public static HttpClient Client(DvpApiFactory factory, string? key, string? clientIp = null)
    {
        var client = factory.CreateDefaultClient();
        if (key is not null) client.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", key);
        if (clientIp is not null) client.DefaultRequestHeaders.Add(ClientIpStartupFilter.Header, clientIp);
        return client;
    }
}

public sealed class ApiKeyFactory : DvpApiFactory
{
    public ApiKeyFactory() => Settings = TestApiKeys.All();
}

/// <summary>Test bắt buộc v1.18 (contract mục 19).</summary>
public sealed class ApiKeyTests(ApiKeyFactory factory) : IClassFixture<ApiKeyFactory>
{
    private static async Task<List<JsonObject>> AuditAsync(DvpApiFactory factory, string action)
    {
        using var admin = TestApiKeys.Client(factory, TestApiKeys.Main);
        using var response = await admin.GetAsync($"/api/admin/audit?action={action}&pageSize=100");
        await Expect.Status(response, HttpStatusCode.OK);
        return Json.Objects((await Json.ReadObjectAsync(response))["items"]).Where(i => (string?)i["action"] == action).ToList();
    }

    /// <summary>#1: khoá đúng có mọi quyền; GET mọi màn, POST đồng bộ và POST quản trị chạy không cần XSRF.</summary>
    [Fact]
    public async Task Valid_key_has_every_permission_and_writes_without_xsrf()
    {
        await using var synced = new TosSyncFactory { Settings = TestApiKeys.All() };
        using var client = TestApiKeys.Client(synced, TestApiKeys.Main);

        using (var meResponse = await client.GetAsync("/api/auth/me"))
        {
            await Expect.Status(meResponse, HttpStatusCode.OK);
            var me = await Json.ReadObjectAsync(meResponse);
            Assert.Equal(Demo.Admin, (string?)me["userName"]);
            Assert.Equal(Rbac.All, Json.Strings(me["permissions"]));
            Assert.Equal(Demo.Tabs, Json.Strings(me["tabs"]));
            Assert.Equal("all", (string?)me["workforceScope"]);
            Assert.Equal(["users", "roles", "audit", "settings", "org", "groups"], Json.Strings(me["admin"]));
            Assert.False((bool)me["mustChangePassword"]!);
        }
        foreach (var tab in Demo.Tabs)
        {
            using var dashboard = await client.GetAsync($"/api/dashboard/{tab}?{Demo.Nov2026}");
            await Expect.Status(dashboard, HttpStatusCode.OK);
        }
        using (var sync = await client.PostAsJsonAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Status(sync, HttpStatusCode.OK);
        using (var role = await client.PostAsJsonAsync("/api/admin/roles",
                   new { name = "Tạo bằng khoá", description = "", permissions = new[] { "admin:audit" } }))
            await Expect.Status(role, HttpStatusCode.Created);
        // Không có Set-Cookie phiên nào được cấp hay xoá vì request bằng khoá.
        using var meta = await client.GetAsync("/api/meta");
        await Expect.Status(meta, HttpStatusCode.OK);
        Assert.False(Expect.ClearsSessionCookie(meta));
    }

    /// <summary>#2: mọi lý do từ chối đều 401 api_key_invalid cùng một câu; lý do chỉ có trong nhật ký auth.apikey.failed.</summary>
    [Fact]
    public async Task Rejected_keys_return_one_401_and_are_logged()
    {
        // Tài khoản của khoá "tk-bi-khoa": tạo rồi khoá.
        using (var admin = TestApiKeys.Client(factory, TestApiKeys.Main))
        {
            using var roles = await admin.GetAsync("/api/admin/roles");
            var roleId = (string)Json.Objects(JsonNode.Parse(await roles.Content.ReadAsStringAsync())).First(r => (string?)r["name"] == "Nhân sự")["id"]!;
            using var created = await admin.PostAsJsonAsync("/api/admin/users",
                new { userName = TestApiKeys.DisabledUser, fullName = "Khoá API bị khoá", departmentCode = "HCNS", roleIds = new[] { roleId } });
            await Expect.Status(created, HttpStatusCode.Created);
            var id = (string)(await Json.ReadObjectAsync(created))["user"]!["id"]!;
            using var disable = await admin.PostAsync($"/api/admin/users/{id}/disable", null);
            await Expect.Status(disable, HttpStatusCode.NoContent);
        }
        var before = (await AuditAsync(factory, "auth.apikey.failed")).Count;

        var cases = new (string? Key, string? Ip)[]
        {
            (TestApiKeys.Main + "x", null),  // sai
            ("   ", null),                    // rỗng: TestServer bỏ header giá trị "" nên thử bằng chỉ khoảng trắng
            (TestApiKeys.Expired, null),      // hết hạn
            (TestApiKeys.IpBound, "10.0.0.9"), // sai IP
            (TestApiKeys.Disabled, null),     // tài khoản bị khoá
            (TestApiKeys.Missing, null),      // tài khoản không tồn tại
        };
        var titles = new HashSet<string>();
        foreach (var (key, ip) in cases)
        {
            using var client = TestApiKeys.Client(factory, key, ip);
            using var response = await client.GetAsync("/api/meta");
            var problem = await Expect.Problem(response, HttpStatusCode.Unauthorized, "api_key_invalid");
            titles.Add((string)problem["title"]!);
        }
        Assert.Single(titles);

        var failed = await AuditAsync(factory, "auth.apikey.failed");
        Assert.Equal(cases.Length, failed.Count - before);
        Assert.All(failed, row => Assert.DoesNotContain(TestApiKeys.Main, (string)row["detail"]!));

        // Khoá giới hạn IP dùng được từ đúng IP đó.
        using var allowed = TestApiKeys.Client(factory, TestApiKeys.IpBound, TestApiKeys.AllowedIp);
        using var ok = await allowed.GetAsync("/api/meta");
        await Expect.Status(ok, HttpStatusCode.OK);
    }

    /// <summary>#3: có X-Api-Key sai kèm cookie hợp lệ vẫn 401, không rơi về cookie; phiên cookie không bị xoá.</summary>
    [Fact]
    public async Task Wrong_key_with_valid_cookie_is_still_rejected()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/meta");
        request.Headers.Add("X-Api-Key", "khoa-sai");
        using var response = await session.Http.SendAsync(request);
        await Expect.Problem(response, HttpStatusCode.Unauthorized, "api_key_invalid");
        Assert.False(Expect.ClearsSessionCookie(response));

        // Khoá đúng kèm cookie của người khác: định danh là tài khoản của khoá.
        var withKey = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        withKey.Headers.Add("X-Api-Key", TestApiKeys.Main);
        using var me = await session.Http.SendAsync(withKey);
        await Expect.Status(me, HttpStatusCode.OK);
        Assert.Equal(Demo.Admin, (string?)(await Json.ReadObjectAsync(me))["userName"]);

        await session.GetObjectAsync("/api/meta"); // phiên cookie vẫn sống
    }

    /// <summary>#8: khoá không dùng cho login/logout/change-password (403); logout bằng khoá không đá phiên web của tài khoản.</summary>
    [Fact]
    public async Task Key_cannot_be_used_for_session_endpoints()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Admin, factory.DemoPassword);

        using var key = TestApiKeys.Client(factory, TestApiKeys.Main);
        foreach (var path in new[] { "/api/auth/logout", "/api/auth/change-password", "/api/auth/login", "/API/Auth/Logout/" })
        {
            using var response = await key.PostAsJsonAsync(path, new { userName = Demo.Admin, password = "x", currentPassword = "x", newPassword = "x" });
            await Expect.Problem(response, HttpStatusCode.Forbidden, "forbidden");
            Assert.False(response.Headers.Contains("Set-Cookie"));
        }

        await session.GetObjectAsync("/api/meta"); // phiên web của admin vẫn sống
    }

    /// <summary>#8: xem Nhân sự bằng cookie rồi bằng khoá của cùng tài khoản, cùng IP → 2 dòng view.workforce.</summary>
    [Fact]
    public async Task View_by_key_is_logged_separately_from_cookie_view()
    {
        const string ip = "10.77.77.77";
        using (var session = new ApiSession(factory, clientIp: ip))
        {
            await session.LoginAsync(Demo.Bgd, factory.DemoPassword);
            await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
        }
        using (var key = TestApiKeys.Client(factory, TestApiKeys.Bgd, clientIp: ip))
        using (var response = await key.GetAsync($"/api/dashboard/workforce?{Demo.Nov2026}"))
            await Expect.Status(response, HttpStatusCode.OK);

        var views = (await AuditAsync(factory, "view.workforce")).Where(v => (string?)v["ip"] == ip).ToList();
        Assert.Equal(2, views.Count);
        Assert.Single(views, v => ((string?)v["detail"])?.Contains("apiKey: khoa-bgd") == true);
    }

    /// <summary>#4: không có header thì cookie, XSRF, must_change_password như cũ.</summary>
    [Fact]
    public async Task Without_header_cookie_xsrf_and_password_change_are_unchanged()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);
        using (var noXsrf = await session.PostAsync("/api/me/filters", MeApi.Filter("khong-xsrf"), withXsrf: false))
            await Expect.Problem(noXsrf, HttpStatusCode.BadRequest, "xsrf_invalid");

        using var anonymous = TestApiKeys.Client(factory, key: null);
        using (var unauthenticated = await anonymous.GetAsync("/api/meta"))
            await Expect.Problem(unauthenticated, HttpStatusCode.Unauthorized, "unauthenticated");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (_, temporary, _) = await admin.CreateUserAsync("apikey.doimk", "HCNS", "Nhân sự");
        using var fresh = new ApiSession(factory);
        await fresh.LoginAsync("apikey.doimk", temporary);
        using var blocked = await fresh.GetAsync("/api/meta");
        await Expect.Problem(blocked, HttpStatusCode.Forbidden, "must_change_password");
    }

    /// <summary>#5: dò khoá vượt hạn mức đăng nhập theo IP → 429; khoá sai và đăng nhập dùng chung bộ đếm.</summary>
    [Fact]
    public async Task Guessing_keys_hits_login_rate_limit()
    {
        const int limit = 3;
        await using var strict = new DvpApiFactory { LoginPerMinute = limit, Settings = TestApiKeys.All() };
        using var guesser = TestApiKeys.Client(strict, "doan-khoa", "10.7.7.7");
        for (var i = 0; i < limit - 1; i++)
        {
            using var wrong = await guesser.GetAsync("/api/meta");
            await Expect.Problem(wrong, HttpStatusCode.Unauthorized, "api_key_invalid");
        }
        using (var login = new ApiSession(strict, clientIp: "10.7.7.7"))
        using (var failedLogin = await login.PostLoginAsync("khong.co.ai", "sai"))
            await Expect.Problem(failedLogin, HttpStatusCode.Unauthorized, "invalid_credentials");

        using var rejected = await guesser.GetAsync("/api/meta");
        Expect.RetryAfterSeconds(await Expect.Problem(rejected, HttpStatusCode.TooManyRequests, "rate_limited"));

        // Khoá đúng không tính vào hạn mức đăng nhập; IP khác không bị ảnh hưởng.
        using var owner = TestApiKeys.Client(strict, TestApiKeys.Main, "10.7.7.8");
        for (var i = 0; i < limit + 1; i++)
        {
            using var ok = await owner.GetAsync("/api/meta");
            await Expect.Status(ok, HttpStatusCode.OK);
        }
    }

    public static TheoryData<string, string> BadConfigs() => new()
    {
        { "thiếu UserName", "ApiKeys:0:Name=a|ApiKeys:0:KeyHash=" + TestApiKeys.Hash("k1") },
        { "hash sai", "ApiKeys:0:Name=a|ApiKeys:0:KeyHash=abc123|ApiKeys:0:UserName=admin" },
        { "trùng Name", "ApiKeys:0:Name=a|ApiKeys:0:KeyHash=" + TestApiKeys.Hash("k1") + "|ApiKeys:0:UserName=admin"
            + "|ApiKeys:1:Name=A|ApiKeys:1:KeyHash=" + TestApiKeys.Hash("k2") + "|ApiKeys:1:UserName=admin" },
        { "trùng KeyHash", "ApiKeys:0:Name=a|ApiKeys:0:KeyHash=" + TestApiKeys.Hash("k1") + "|ApiKeys:0:UserName=admin"
            + "|ApiKeys:1:Name=b|ApiKeys:1:KeyHash=" + TestApiKeys.Hash("k1").ToLowerInvariant() + "|ApiKeys:1:UserName=admin" },
    };

    /// <summary>#6: cấu hình sai thì không khởi động, lỗi nêu phần tử nhưng không in hash.</summary>
    [Theory]
    [MemberData(nameof(BadConfigs))]
    public async Task Invalid_configuration_stops_startup(string reason, string settings)
    {
        var pairs = settings.Split('|').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
        await using var broken = new DvpApiFactory { Settings = pairs };
        var error = Assert.ThrowsAny<Exception>(() => broken.CreateClient());
        var text = error.ToString();
        Assert.Contains("ApiKeys:", text);
        Assert.DoesNotContain(TestApiKeys.Hash("k1"), text, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrEmpty(reason));
    }

    /// <summary>#6: ApiKeys trống thì mọi request có X-Api-Key nhận 401.</summary>
    [Fact]
    public async Task Empty_configuration_rejects_every_key()
    {
        await using var plain = new DvpApiFactory();
        using var client = TestApiKeys.Client(plain, TestApiKeys.Main);
        using var response = await client.GetAsync("/api/meta");
        await Expect.Problem(response, HttpStatusCode.Unauthorized, "api_key_invalid");
    }

    /// <summary>#7: /api/me/filters bằng khoá lưu dưới tài khoản UserName; nhật ký ghi actor = UserName kèm tên khoá.</summary>
    [Fact]
    public async Task Key_acts_as_its_account_in_personal_data_and_audit()
    {
        using var client = TestApiKeys.Client(factory, TestApiKeys.Bgd, "10.4.4.4");
        using (var created = await client.PostAsJsonAsync("/api/me/filters", MeApi.Filter("Lưu bằng khoá")))
            await Expect.Status(created, HttpStatusCode.Created);
        using (var role = await client.PostAsJsonAsync("/api/admin/roles",
                   new { name = "Vai trò của khoá bgd", description = "", permissions = new[] { "container.tp_mix.view" } }))
            await Expect.Status(role, HttpStatusCode.Created);
        using (var again = await client.GetAsync("/api/meta"))
            await Expect.Status(again, HttpStatusCode.OK);

        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        Assert.Contains("Lưu bằng khoá", await MeApi.FilterNamesAsync(bgd));

        var create = Assert.Single(await AuditAsync(factory, "role.create"), r => ((string)r["detail"]!).Contains("Vai trò của khoá bgd"));
        Assert.Equal(Demo.Bgd, (string?)create["userName"]);
        Assert.EndsWith("[apiKey: khoa-bgd]", (string)create["detail"]!);

        // auth.apikey: 1 dòng cho khoá này từ IP này trong 10 phút, dù đã gọi 3 lần.
        var used = (await AuditAsync(factory, "auth.apikey")).Where(r => (string?)r["ip"] == "10.4.4.4").ToList();
        var row = Assert.Single(used);
        Assert.Equal(Demo.Bgd, (string?)row["userName"]);
        Assert.Contains("khoa-bgd", (string)row["detail"]!);
    }
}
