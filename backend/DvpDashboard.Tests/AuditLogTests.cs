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
    public async Task Failed_password_change_is_recorded()
    {
        using (var session = new ApiSession(factory))
        {
            await session.LoginAsync(Demo.KhaiThac, factory.DemoPassword);
            using var wrong = await session.PostAsync("/api/auth/change-password",
                new { currentPassword = "sai-mat-khau-doi", newPassword = Secrets.NewPassword() });
            await Expect.ValidationError(wrong, "currentPassword");
        }
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        var items = await ItemsAsync(admin.Session, $"user={Demo.KhaiThac}&action=password.change_failed");

        Assert.Contains(items, i => (string?)i["userName"] == Demo.KhaiThac);
        Assert.All(items, i => Assert.DoesNotContain("sai-mat-khau-doi", (string?)i["detail"] ?? ""));
    }

    [Fact]
    public async Task Repeated_views_of_same_period_are_recorded_once()
    {
        using (var session = new ApiSession(factory))
        {
            await session.LoginAsync(Demo.KyThuat, factory.DemoPassword);
            for (var i = 0; i < 20; i++)
                await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
            await session.GetObjectAsync("/api/dashboard/workforce?periodType=month&year=2026&index=10");
        }
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        var views = await ItemsAsync(admin.Session, $"user={Demo.KyThuat}&action=view.workforce");

        // 20 lần cùng kỳ = 1 dòng; đổi kỳ = thêm 1 dòng.
        Assert.Equal(2, views.Count);
        Assert.Single(views, v => ((string?)v["detail"])?.Contains("11/2026") == true);
        Assert.Single(views, v => ((string?)v["detail"])?.Contains("10/2026") == true);
    }

    [Fact]
    public async Task Same_view_from_another_ip_is_recorded_again()
    {
        // Contract mục 7: gộp theo người, IP, kỳ, phạm vi. Hai máy khác nhau cùng một tài khoản là dấu vết cần giữ.
        foreach (var ip in new[] { "10.1.1.1", "10.1.1.2" })
        {
            using var session = new ApiSession(factory, clientIp: ip);
            await session.LoginAsync(Demo.Bgd, factory.DemoPassword);
            await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
            await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
        }
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        var views = await ItemsAsync(admin.Session, $"user={Demo.Bgd}&action=view.workforce");

        Assert.Equal(["10.1.1.1", "10.1.1.2"], views.Select(v => (string)v["ip"]!).Order());
    }

    [Fact]
    public async Task Typed_user_name_is_cleaned_before_logging()
    {
        var typed = "gia\r\nmao\u200Bten\u202E" + new string('x', 100);
        using (var session = new ApiSession(factory))
        {
            using var response = await session.PostLoginAsync(typed, "sai-mat-khau");
            await Expect.Problem(response, HttpStatusCode.Unauthorized, "invalid_credentials");
        }
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        var items = await ItemsAsync(admin.Session, "user=giamaoten&action=login.failure");

        var entry = Assert.Single(items);
        var logged = (string)entry["userName"]!;
        Assert.StartsWith("giamaoten", logged);
        Assert.InRange(logged.Length, 1, 64);
        Assert.DoesNotContain(logged, c => c is '\r' or '\n' or '\u200B' or '\u202E' || char.IsControl(c));
    }

    /// <summary>Contract v1.6 mục 7: nhiều action cách nhau bằng dấu phẩy, lấy hợp các mục; mỗi mục khớp đúng hoặc tiền tố.</summary>
    [Fact]
    public async Task Several_actions_return_the_union_of_their_matches()
    {
        await using var own = new DvpApiFactory();
        using (var anonymous = new ApiSession(own))
        using (var wrong = await anonymous.PostLoginAsync(Demo.Bgd, "sai-mat-khau-nhieu-action"))
            await Expect.Status(wrong, HttpStatusCode.Unauthorized);
        var admin = await AdminApi.LoginAsync(own);
        using var _ = admin.Session;
        await admin.CreateUserAsync("nhatky.nhieu", null, "Ban Giám đốc");

        static List<string> Actions(IEnumerable<JsonObject> items) => items.Select(i => (string)i["action"]!).Distinct().Order().ToList();

        var union = await ItemsAsync(admin.Session, "action=login.failure,user.create&pageSize=100");
        Assert.Equal(["login.failure", "user.create"], Actions(union));
        // Từng mục riêng lẻ cộng lại đúng bằng hợp: không mất, không lặp dòng nào.
        var failures = await ItemsAsync(admin.Session, "action=login.failure&pageSize=100");
        var creates = await ItemsAsync(admin.Session, "action=user.create&pageSize=100");
        Assert.Equal(failures.Count + creates.Count, union.Count);

        // Tiền tố, khoảng trắng, mục rỗng, mục trùng.
        var prefixes = await ItemsAsync(admin.Session, "action=%20login%20,,user,%20,login&pageSize=100");
        Assert.Equal(Actions(failures), Actions(await ItemsAsync(admin.Session, "action=%20login.failure%20&pageSize=100")));
        Assert.Contains("login.success", Actions(prefixes));
        Assert.Contains("login.failure", Actions(prefixes));
        Assert.Contains("user.create", Actions(prefixes));
        Assert.All(prefixes, i => Assert.Matches("^(login|user)\\.", (string)i["action"]!));
        // Chỉ toàn mục rỗng: như không lọc.
        var all = await admin.Session.GetObjectAsync("/api/admin/audit?pageSize=1");
        Assert.True((int)all["total"]! > union.Count);
        Assert.Equal((int)all["total"]!, (int)(await admin.Session.GetObjectAsync("/api/admin/audit?action=,%20,&pageSize=1"))["total"]!);
        // Ký tự đại diện của LIKE là chữ thường; "user.create" không khớp tiền tố "user.c".
        Assert.Empty(await ItemsAsync(admin.Session, "action=%25,_ogin,user.c"));

        var twenty = string.Join(',', Enumerable.Range(1, 20).Select(i => $"a{i}"));
        using (var ok = await admin.Session.GetAsync($"/api/admin/audit?action={twenty}"))
            await Expect.Status(ok, HttpStatusCode.OK);
        using (var tooMany = await admin.Session.GetAsync($"/api/admin/audit?action={twenty},a21"))
            await Expect.ValidationError(tooMany, "action");
    }

    [Fact]
    public async Task Absurd_date_range_is_rejected()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;

        foreach (var query in new[] { "from=0001-01-01&to=9999-12-31", "from=2025-01-01&to=2026-12-16", "from=abc&to=2026-12-16" })
        {
            using var response = await admin.Session.GetAsync($"/api/admin/audit?{query}");
            await Expect.Problem(response, HttpStatusCode.BadRequest, "validation");
        }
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
