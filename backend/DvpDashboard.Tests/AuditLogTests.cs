using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc #13 và tham số lọc của nhật ký (contract mục 7).</summary>
public sealed class AuditLogTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private static string VietnamToday(int addDays = 0) => DateTime.UtcNow.AddHours(7).AddDays(addDays).ToString("yyyy-MM-dd");

    private static async Task<List<JsonObject>> ItemsAsync(ApiSession admin, string query)
    {
        var page = await admin.GetObjectAsync($"/api/admin/audit?{query}");
        var items = Json.Objects(page["items"]).ToList();
        Assert.True((int?)page["total"] >= items.Count);
        return items;
    }

    [Fact]
    public async Task Login_failure_success_user_create_and_sensitive_views_are_recorded()
    {
        const string wrongPassword = "sai-mat-khau-nhat-ky";
        using (var anonymous = new ApiSession(factory))
        {
            using (var wrong = await anonymous.PostLoginAsync(Demo.NhanSu, wrongPassword))
                await Expect.Status(wrong, HttpStatusCode.Unauthorized);
            using (var unknown = await anonymous.PostLoginAsync("khong.ton.tai.zz", wrongPassword))
                await Expect.Status(unknown, HttpStatusCode.Unauthorized);
        }
        using (var nhanSu = new ApiSession(factory))
        {
            await nhanSu.LoginAsync(Demo.NhanSu, factory.DemoPassword);
            await nhanSu.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
        }
        using (var taiChinh = new ApiSession(factory))
        {
            await taiChinh.LoginAsync(Demo.TaiChinh, factory.DemoPassword);
            await taiChinh.GetObjectAsync($"/api/dashboard/finance?{Demo.Nov2026}");
        }
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (_, temporary, _) = await admin.CreateUserAsync("nhat.ky1", "HCNS", "Nhân sự");

        var nhanSuItems = await ItemsAsync(admin.Session, $"user={Demo.NhanSu}");
        var actions = nhanSuItems.Select(i => (string?)i["action"]).ToList();
        Assert.Contains("login.failure", actions);
        Assert.Contains("login.success", actions);
        Assert.Contains("view.workforce", actions);
        var view = nhanSuItems.First(i => (string?)i["action"] == "view.workforce");
        Assert.Contains("11/2026", (string?)view["detail"]);   // "kèm kỳ và phạm vi"
        Assert.All(nhanSuItems, i => Assert.False(string.IsNullOrWhiteSpace((string?)i["ip"])));

        // Sai tên đăng nhập vẫn ghi, với đúng chuỗi người dùng đã gõ.
        var unknownItems = await ItemsAsync(admin.Session, "user=khong.ton.tai.zz&action=login.failure");
        Assert.Contains(unknownItems, i => (string?)i["userName"] == "khong.ton.tai.zz");

        // userName của nhật ký là người thực hiện; detail nói tài khoản nào được tạo.
        var created = await ItemsAsync(admin.Session, "action=user.create");
        Assert.Contains(created, i => (string?)i["userName"] == Demo.Admin && ((string?)i["detail"])?.Contains("nhat.ky1") == true);

        var financeViews = await ItemsAsync(admin.Session, $"action=view.finance&user={Demo.TaiChinh}");
        Assert.NotEmpty(financeViews);

        // Không bản ghi nào chứa mật khẩu (đã gõ sai, demo, tạm).
        var everything = await ItemsAsync(admin.Session, "pageSize=100");
        Assert.All(everything, i =>
        {
            var detail = (string?)i["detail"] ?? "";
            Assert.DoesNotContain(wrongPassword, detail);
            Assert.DoesNotContain(factory.DemoPassword, detail);
            Assert.DoesNotContain(temporary, detail);
        });
    }

    [Fact]
    public async Task Filters_paging_and_order_follow_contract()
    {
        using (var session = new ApiSession(factory))
        {
            await session.LoginAsync(Demo.Bgd, factory.DemoPassword);
            using var wrong = await session.PostLoginAsync(Demo.Bgd, "sai-mat-khau-loc");
            await Expect.Status(wrong, HttpStatusCode.Unauthorized);
        }
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        // action khớp tiền tố trước dấu chấm; user không phân biệt hoa thường.
        var logins = await ItemsAsync(admin.Session, "user=BGD&action=login");
        Assert.Contains(logins, i => (string?)i["action"] == "login.success");
        Assert.Contains(logins, i => (string?)i["action"] == "login.failure");
        Assert.All(logins, i => Assert.StartsWith("login.", (string?)i["action"]));
        Assert.All(logins, i => Assert.Contains("bgd", (string?)i["userName"]));

        // Mới nhất trước.
        var times = logins.Select(i => DateTimeOffset.Parse((string)i["at"]!)).ToList();
        Assert.Equal(times.OrderByDescending(t => t), times);

        // Ngày tính theo giờ Việt Nam, lấy cả ngày đầu và ngày cuối.
        Assert.NotEmpty(await ItemsAsync(admin.Session, $"user=bgd&from={VietnamToday()}&to={VietnamToday()}"));
        Assert.Empty(await ItemsAsync(admin.Session, $"user=bgd&from={VietnamToday(1)}&to={VietnamToday(1)}"));

        var page = await admin.Session.GetObjectAsync("/api/admin/audit?pageSize=1&page=1");
        Assert.Single(page["items"]!.AsArray());
        Assert.True((int?)page["total"] >= 2);

        // Trang rất xa: không tràn số khi tính vị trí bỏ qua, trả trang rỗng với total đúng.
        var total = (int?)(await admin.Session.GetObjectAsync("/api/admin/audit?pageSize=100"))["total"];
        var farPage = await admin.Session.GetObjectAsync($"/api/admin/audit?page={int.MaxValue}&pageSize=100");
        Assert.Empty(farPage["items"]!.AsArray());
        Assert.Equal(total, (int?)farPage["total"]);

        foreach (var bad in new[] { "pageSize=0", "pageSize=101", "page=0" })
        {
            using var response = await admin.Session.GetAsync($"/api/admin/audit?{bad}");
            await Expect.Problem(response, HttpStatusCode.BadRequest, "validation");
        }
    }
}
