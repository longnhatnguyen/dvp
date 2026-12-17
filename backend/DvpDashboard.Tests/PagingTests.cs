using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Phân trang, lọc, sắp xếp ở máy chủ (contract v1.6 mục 14) cho lịch sử đồng bộ, danh sách chuyến và nhật ký:
/// <c>{items,total,page,pageSize}</c>, biên <c>total</c>, trang rỗng, <c>pageSize</c> tối đa 100, <c>sort</c>/<c>dir</c> sai trả 400.
/// </summary>
public sealed class PagingTests
{
    [Fact]
    public async Task Sync_runs_are_paged_newest_first()
    {
        await using var factory = new TosSyncFactory();
        using var admin = await AdminAsync(factory);
        foreach (var (from, to) in new[] { ("2026-09-01", "2026-09-30"), ("2026-10-01", "2026-10-31"), ("2026-11-01", "2026-11-30") })
            await SyncAsync(admin, from, to);

        var first = await admin.GetObjectAsync("/api/sync/runs?pageSize=2");
        AssertPage(first, total: 3, page: 1, pageSize: 2);
        Assert.Equal(["2026-11-01", "2026-10-01"], Froms(first));
        Assert.NotNull((string?)first["lastSuccessAt"]);

        var last = await admin.GetObjectAsync("/api/sync/runs?pageSize=2&page=2");
        AssertPage(last, total: 3, page: 2, pageSize: 2);
        Assert.Equal(["2026-09-01"], Froms(last));

        // Trang sau dòng cuối: rỗng, total vẫn đúng, giờ thành công gần nhất vẫn có.
        var beyond = await admin.GetObjectAsync("/api/sync/runs?pageSize=2&page=3");
        AssertPage(beyond, total: 3, page: 3, pageSize: 2);
        Assert.Empty(Json.Objects(beyond["items"]));
        Assert.Equal((string?)first["lastSuccessAt"], (string?)beyond["lastSuccessAt"]);

        Assert.Equal(["2026-09-01", "2026-10-01", "2026-11-01"], Froms(await admin.GetObjectAsync("/api/sync/runs?sort=startedAt&dir=asc")));
        AssertPage(await admin.GetObjectAsync("/api/sync/runs"), total: 3, page: 1, pageSize: 20);
        AssertPage(await admin.GetObjectAsync("/api/sync/runs?pageSize=100"), total: 3, page: 1, pageSize: 100);

        await AssertRejectedAsync(admin, "/api/sync/runs", "pageSize=101", "pageSize");
        await AssertRejectedAsync(admin, "/api/sync/runs", "pageSize=0", "pageSize");
        await AssertRejectedAsync(admin, "/api/sync/runs", "page=0", "page");
        await AssertRejectedAsync(admin, "/api/sync/runs", "sort=error", "sort");
        await AssertRejectedAsync(admin, "/api/sync/runs", "dir=up", "dir");
    }

    [Fact]
    public async Task Vessels_are_filtered_sorted_and_paged_on_the_server()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-11-02", "MSCA2026", "DS", "2", 1).Ship("MSCA2026", atd: "2026-11-03 08:00")
            .Move("2026-11-04", "CMAB2026", "DS", "2", 1, op: "CMA").Ship("CMAB2026", atd: "2026-11-05 08:00", op: "CMA")
            .Move("2026-11-06", "MSCC2026", "DS", "2", 1).Ship("MSCC2026", atd: "2026-11-07 08:00")
            .Move("2026-11-08", "MSCD2026", "DS", "2", 1).Ship("MSCD2026", atd: null, lastWork: "2026-11-08 10:00")
            .Move("2026-10-08", "MSCE2026", "DS", "2", 1).Ship("MSCE2026", atd: "2026-10-09 08:00");
        using var admin = await AdminAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        // Mặc định: theo ATD tăng dần, chuyến chưa rời cảng cuối cùng.
        var november = await admin.GetObjectAsync("/api/sync/vessels?month=2026-11");
        AssertPage(november, total: 4, page: 1, pageSize: 50);
        Assert.Equal(["MSCA2026", "CMAB2026", "MSCC2026", "MSCD2026"], Keys(november));

        Assert.Equal(["MSCC2026", "CMAB2026", "MSCA2026", "MSCD2026"], Keys(await admin.GetObjectAsync("/api/sync/vessels?month=2026-11&dir=desc")));
        Assert.Equal(["MSCD2026", "MSCC2026", "MSCA2026", "CMAB2026"],
            Keys(await admin.GetObjectAsync("/api/sync/vessels?month=2026-11&sort=shipKey&dir=desc")));
        Assert.Equal(["CMAB2026", "MSCA2026", "MSCC2026", "MSCD2026"], Keys(await admin.GetObjectAsync("/api/sync/vessels?month=2026-11&sort=operator")));
        // Cùng kỳ thì theo ShipKey: chuyển trang không lặp hay sót chuyến.
        Assert.Equal(["MSCE2026", "CMAB2026"], Keys(await admin.GetObjectAsync("/api/sync/vessels?sort=period&pageSize=2")));

        // Lọc: hãng khớp đúng, ShipKey chứa chuỗi, không lọc tháng thì lấy mọi tháng.
        Assert.Equal(["CMAB2026"], Keys(await admin.GetObjectAsync("/api/sync/vessels?operator=CMA")));
        var search = await admin.GetObjectAsync("/api/sync/vessels?q=SCC");
        AssertPage(search, total: 1, page: 1, pageSize: 50);
        Assert.Equal(["MSCC2026"], Keys(search));
        AssertPage(await admin.GetObjectAsync("/api/sync/vessels"), total: 5, page: 1, pageSize: 50);
        // Ký tự đại diện của LIKE là chữ thường, không khớp mọi dòng.
        AssertPage(await admin.GetObjectAsync("/api/sync/vessels?q=%25"), total: 0, page: 1, pageSize: 50);

        // Biên total: trang cuối đủ 1 dòng, trang sau đó rỗng.
        var lastPage = await admin.GetObjectAsync("/api/sync/vessels?month=2026-11&pageSize=3&page=2");
        AssertPage(lastPage, total: 4, page: 2, pageSize: 3);
        Assert.Equal(["MSCD2026"], Keys(lastPage));
        var beyond = await admin.GetObjectAsync("/api/sync/vessels?month=2026-11&pageSize=2&page=3");
        AssertPage(beyond, total: 4, page: 3, pageSize: 2);
        Assert.Empty(Json.Objects(beyond["items"]));

        await AssertRejectedAsync(admin, "/api/sync/vessels", "pageSize=101", "pageSize");
        await AssertRejectedAsync(admin, "/api/sync/vessels", "sort=teu", "sort");
        await AssertRejectedAsync(admin, "/api/sync/vessels", "dir=DESC", "dir");
        await AssertRejectedAsync(admin, "/api/sync/vessels", "month=2026-13", "month");
        await AssertRejectedAsync(admin, "/api/sync/vessels", $"q={new string('A', 65)}", "q");
    }

    [Fact]
    public async Task Audit_is_sorted_and_paged_with_a_stable_order()
    {
        await using var factory = new DvpApiFactory();
        using var admin = await AdminAsync(factory);
        foreach (var user in new[] { Demo.Bgd, Demo.NhanSu, Demo.KyThuat })
        {
            using var session = new ApiSession(factory);
            await session.LoginAsync(user, factory.DemoPassword);
        }

        var all = await admin.GetObjectAsync("/api/admin/audit?action=login&pageSize=100");
        var total = (int)all["total"]!;
        Assert.True(total >= 4, $"cần ít nhất 4 lượt đăng nhập, có {total}");
        AssertPage(all, total, page: 1, pageSize: 100);

        var byUser = Json.Objects((await admin.GetObjectAsync("/api/admin/audit?action=login&sort=userName&pageSize=100"))["items"])
            .Select(i => (string)i["userName"]!).ToList();
        Assert.Equal(byUser.Order(StringComparer.OrdinalIgnoreCase), byUser);
        var oldestFirst = Json.Objects((await admin.GetObjectAsync("/api/admin/audit?action=login&dir=asc&pageSize=100"))["items"])
            .Select(i => DateTimeOffset.Parse((string)i["at"]!)).ToList();
        Assert.Equal(oldestFirst.Order(), oldestFirst);

        // Ghép các trang cỡ 1 lại phải ra đúng trang cỡ 100: không lặp, không sót dòng nào khi chuyển trang.
        var paged = new List<string>();
        for (var page = 1; page <= total; page++)
        {
            var one = await admin.GetObjectAsync($"/api/admin/audit?action=login&pageSize=1&page={page}");
            AssertPage(one, total, page, pageSize: 1);
            paged.AddRange(Json.Objects(one["items"]).Select(i => i.ToJsonString()));
        }
        Assert.Equal(Json.Objects(all["items"]).Select(i => i.ToJsonString()), paged);
        Assert.Empty(Json.Objects((await admin.GetObjectAsync($"/api/admin/audit?action=login&pageSize=1&page={total + 1}"))["items"]));

        await AssertRejectedAsync(admin, "/api/admin/audit", "pageSize=101", "pageSize");
        await AssertRejectedAsync(admin, "/api/admin/audit", "sort=detail", "sort");
        await AssertRejectedAsync(admin, "/api/admin/audit", "sort=ip", "sort");
        await AssertRejectedAsync(admin, "/api/admin/audit", "dir=sideways", "dir");
    }

    private static async Task<ApiSession> AdminAsync(DvpApiFactory factory)
    {
        var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        return admin;
    }

    private static async Task SyncAsync(ApiSession admin, string from, string to)
    {
        using var response = await admin.PostAsync("/api/sync/tos", new { from, to });
        await Expect.Status(response, HttpStatusCode.OK);
    }

    private static async Task AssertRejectedAsync(ApiSession session, string path, string query, string field)
    {
        using var response = await session.GetAsync($"{path}?{query}");
        await Expect.ValidationError(response, field);
    }

    private static void AssertPage(JsonObject body, int total, int page, int pageSize) =>
        Assert.Equal((total, page, pageSize), ((int)body["total"]!, (int)body["page"]!, (int)body["pageSize"]!));

    private static List<string> Froms(JsonObject page) => Json.Objects(page["items"]).Select(r => (string)r["from"]!).ToList();

    private static List<string> Keys(JsonObject page) => Json.Objects(page["items"]).Select(v => (string)v["shipKey"]!).ToList();
}
