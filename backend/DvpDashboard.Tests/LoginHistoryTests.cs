using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc v1.16 #2 (contract mục 18.2): lịch sử đăng nhập cho quản trị và của chính mình; cột User-Agent của nhật ký.</summary>
public sealed class LoginHistoryTests
{
    private static async Task<List<JsonObject>> ItemsAsync(ApiSession session, string url) =>
        Json.Objects((await session.GetObjectAsync(url))["items"]).ToList();

    private static List<string> Results(IEnumerable<JsonObject> items) => items.Select(i => (string)i["result"]!).ToList();

    [Fact]
    public async Task Admin_filters_by_result_and_user_and_me_sees_only_own_rows()
    {
        await using var factory = new DvpApiFactory();

        // bgd: sai bằng tên viết hoa, đăng nhập, đăng xuất. "bgd.x" (không tồn tại, chỉ chứa tên bgd) không phải của bgd.
        // Tài chính: sai rồi đăng nhập. Kỹ thuật: bị khoá tạm.
        using (var anonymous = new ApiSession(factory))
        {
            using (var wrong = await anonymous.PostLoginAsync(Demo.Bgd.ToUpperInvariant(), "sai-mat-khau"))
                await Expect.Status(wrong, HttpStatusCode.Unauthorized);
            using (var other = await anonymous.PostLoginAsync("bgd.x", "sai-mat-khau"))
                await Expect.Status(other, HttpStatusCode.Unauthorized);
            using (var wrong = await anonymous.PostLoginAsync(Demo.TaiChinh, "sai-mat-khau"))
                await Expect.Status(wrong, HttpStatusCode.Unauthorized);
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                using var wrong = await anonymous.PostLoginAsync(Demo.KyThuat, $"sai-{attempt}");
                await Expect.Status(wrong, HttpStatusCode.Unauthorized);
            }
        }
        using (var bgd = new ApiSession(factory))
        {
            await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
            using var logout = await bgd.PostAsync("/api/auth/logout");
            Assert.True(logout.IsSuccessStatusCode);
        }
        using var taiChinh = new ApiSession(factory);
        await taiChinh.LoginAsync(Demo.TaiChinh, factory.DemoPassword);

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        // Không lọc: chỉ 4 loại đăng nhập/đăng xuất, không lẫn action khác của nhật ký.
        var all = await ItemsAsync(admin.Session, "/api/admin/login-history?pageSize=100");
        Assert.All(Results(all), r => Assert.Contains(r, new[] { "success", "failure", "locked", "logout" }));

        var failures = await ItemsAsync(admin.Session, "/api/admin/login-history?result=failure&pageSize=100");
        Assert.All(Results(failures), r => Assert.Equal("failure", r));
        Assert.Contains(failures, i => (string?)i["userName"] == Demo.Bgd);
        Assert.Contains(failures, i => (string?)i["userName"] == "bgd.x");
        Assert.Contains(failures, i => (string?)i["userName"] == Demo.TaiChinh);

        var locked = await ItemsAsync(admin.Session, "/api/admin/login-history?result=locked&pageSize=100");
        Assert.Equal([Demo.KyThuat], locked.Select(i => (string)i["userName"]!));

        var bgdRows = await ItemsAsync(admin.Session, $"/api/admin/login-history?user={Demo.Bgd}&result=success,logout&pageSize=100");
        Assert.Equal(["logout", "success"], Results(bgdRows).Order(StringComparer.Ordinal));
        Assert.All(bgdRows, i => Assert.Equal(Demo.Bgd, (string?)i["userName"]));

        foreach (var bad in new[] { "ok", "success,bogus", "SUCCESS" })
        {
            using var response = await admin.Session.GetAsync($"/api/admin/login-history?result={bad}");
            await Expect.ValidationError(response, "result");
        }

        // Dòng nhật ký mang tên khác hoa thường (vd ghi từ trước khi tên được chuẩn hoá): vẫn là của bgd.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
            db.AuditEntries.Add(new AuditEntry
            {
                AtUtc = DateTime.UtcNow.AddDays(-1), UserName = "BGD", Action = "login.failure", Detail = "Sai mật khẩu.", Ip = "10.0.0.9",
            });
            db.AuditEntries.Add(new AuditEntry
            {
                AtUtc = DateTime.UtcNow.AddDays(-91), UserName = Demo.Bgd, Action = "login.success", Detail = "Quá 90 ngày.", Ip = "10.0.0.9",
            });
            await db.SaveChangesAsync();
        }

        // Của chính mình: tên khớp đúng, không phân biệt hoa thường; không có dòng người khác (kể cả "bgd.x"); 90 ngày; mới nhất trước.
        using var bgdAgain = new ApiSession(factory);
        await bgdAgain.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var mine = await ItemsAsync(bgdAgain, "/api/me/login-history");
        Assert.All(mine, i => Assert.Equal(Demo.Bgd, ((string)i["userName"]!).ToLowerInvariant()));
        Assert.Equal(["success", "logout", "success", "failure", "failure"], Results(mine));
        Assert.Equal("BGD", (string?)mine[^1]["userName"]);
        Assert.DoesNotContain(mine, i => (string?)i["detail"] == "Quá 90 ngày.");
        Assert.Equal(mine.Select(i => (string)i["at"]!).OrderByDescending(a => a, StringComparer.Ordinal), mine.Select(i => (string)i["at"]!));

        // Không nhận tham số user: thêm vào cũng chỉ ra dòng của mình.
        var spoof = await ItemsAsync(bgdAgain, $"/api/me/login-history?user={Demo.TaiChinh}");
        Assert.All(spoof, i => Assert.Equal(Demo.Bgd, ((string)i["userName"]!).ToLowerInvariant()));

        // Mặc định 20 dòng mỗi trang, tối đa 100.
        var page = await bgdAgain.GetObjectAsync("/api/me/login-history");
        Assert.Equal(20, (int)page["pageSize"]!);
        Assert.Equal(5, (int)page["total"]!);
        using (var tooLarge = await bgdAgain.GetAsync("/api/me/login-history?pageSize=101"))
            await Expect.ValidationError(tooLarge, "pageSize");

        // Người không có admin:audit không xem được lịch sử của người khác.
        using (var forbidden = await taiChinh.GetAsync("/api/admin/login-history"))
            await Expect.Problem(forbidden, HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task User_agent_is_recorded_cleaned_and_cut_to_256()
    {
        await using var factory = new DvpApiFactory();
        var longAgent = "Mozilla/5.0\u0007 (Windows NT 10.0)\u0001 " + new string('x', 400);
        using (var browser = new ApiSession(factory))
        {
            Assert.True(browser.Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", longAgent));
            await browser.LoginAsync(Demo.Bgd, factory.DemoPassword);
        }
        using (var plain = new ApiSession(factory))
        {
            Assert.True(plain.Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Macintosh) Safari/605.1"));
            await plain.LoginAsync(Demo.TaiChinh, factory.DemoPassword);
        }

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var bgd = Assert.Single(await ItemsAsync(admin.Session, $"/api/admin/login-history?user={Demo.Bgd}&result=success"));
        var agent = (string)bgd["userAgent"]!;
        Assert.Equal(256, agent.Length);
        Assert.StartsWith("Mozilla/5.0 (Windows NT 10.0) xxx", agent);
        Assert.DoesNotContain(agent, char.IsControl);

        var finance = Assert.Single(await ItemsAsync(admin.Session, $"/api/admin/login-history?user={Demo.TaiChinh}&result=success"));
        Assert.Equal("Mozilla/5.0 (Macintosh) Safari/605.1", (string?)finance["userAgent"]);

        // Nhật ký chung (mục 7) cũng có userAgent, cả dòng không phải đăng nhập (tạo tài khoản qua handler).
        await admin.CreateUserAsync("ua.moi", null, "Khai thác");
        var created = Assert.Single(Json.Objects((await admin.Session.GetObjectAsync("/api/admin/audit?action=user.create"))["items"]));
        Assert.True(created.ContainsKey("userAgent"));
        var login = Json.Objects((await admin.Session.GetObjectAsync($"/api/admin/audit?action=login.success&user={Demo.Bgd}"))["items"]).Single();
        Assert.Equal(agent, (string?)login["userAgent"]);
    }
}
