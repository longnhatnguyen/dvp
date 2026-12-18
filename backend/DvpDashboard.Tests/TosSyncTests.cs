using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Đồng bộ TOS qua HTTP với TOS giả (contract mục 12): quyền, idempotent, không chạy song song, kỳ ghi nhận, lỗi giữa chừng.</summary>
public sealed class TosSyncTests
{
    private const string Nov = "periodType=month&year=2026&index=11&compare=plan";
    private const string Oct = "periodType=month&year=2026&index=10&compare=plan";

    [Fact]
    public async Task Sync_api_needs_login_and_data_sync_permission()
    {
        await using var factory = new TosSyncFactory();

        using (var anonymous = new ApiSession(factory))
        {
            using var post = await anonymous.PostAsync("/api/sync/tos", new { });
            await Expect.Problem(post, HttpStatusCode.Unauthorized, "unauthenticated");
            using var runs = await anonymous.GetAsync("/api/sync/runs");
            await Expect.Problem(runs, HttpStatusCode.Unauthorized, "unauthenticated");
        }

        using (var bgd = new ApiSession(factory))
        {
            var me = await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
            Assert.False((bool)me["canSyncData"]!);
            using var post = await bgd.PostAsync("/api/sync/tos", new { });
            await Expect.Problem(post, HttpStatusCode.Forbidden, "forbidden");
            using var runs = await bgd.GetAsync("/api/sync/runs");
            await Expect.Problem(runs, HttpStatusCode.Forbidden, "forbidden");
            using var vessels = await bgd.GetAsync("/api/sync/vessels?month=2026-11");
            await Expect.Problem(vessels, HttpStatusCode.Forbidden, "forbidden");
            using var put = await bgd.PutAsync("/api/sync/vessels/X/period", new { period = "2026-11", reason = "thử quyền" });
            await Expect.Problem(put, HttpStatusCode.Forbidden, "forbidden");
        }

        using var admin = new ApiSession(factory);
        var adminMe = await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        Assert.True((bool)adminMe["canSyncData"]!);
        var status = await admin.GetObjectAsync("/api/sync/runs");
        Assert.Null((string?)status["lastSuccessAt"]);
        Assert.Empty(Json.Objects(status["items"]));
        var tree = await admin.GetObjectAsync("/api/admin/permissions");
        Assert.Contains("data.sync", Json.Objects(tree["groups"]).SelectMany(g => Json.Objects(g["permissions"])).Select(p => (string)p["code"]!));
        Assert.Contains("data.sync", Json.Strings(adminMe["permissions"]));
    }

    [Fact]
    public async Task Running_the_same_range_again_does_not_double_the_numbers()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-11-10", "SHIPA2026", "DS", "2", 10)
            .Move("2026-11-11", "SHIPA2026", "LD", "4", 5, fullEmpty: "E")
            .Move("2026-11-11", "SHIPA2026", "SD", "4", 3) // đảo chuyển: không tính sản lượng
            .Ship("SHIPA2026", atd: "2026-11-12 08:00")
            .Invoice("2026-11-10", 1_000_000)
            .Trucks("2026-11-10", 2, 60m)
            .Dwelled("2026-11-10", 3, 9m)
            .Workers("2026-11", 5);
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var bgd = new ApiSession(factory); // admin không xem được màn số liệu
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);

        var before = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
        Assert.Null((double?)Json.Kpi(before, "teu")["value"]); // chưa đồng bộ: không có số, không phải 0
        Assert.Equal("tos", (string?)Json.Kpi(before, "teu")["source"]);

        var first = await SyncAsync(admin, "2026-10-01", "2026-11-30");
        var second = await SyncAsync(admin, "2026-10-01", "2026-11-30");
        var overlapping = await SyncAsync(admin, "2026-11-05", "2026-11-20");
        foreach (var rows in new[] { "containerRows", "gateRows", "dwellRows" })
            Assert.Equal((int)first[rows]!, (int)second[rows]!);
        // v1.14: thôi đồng bộ doanh thu, chấm công. Số đã có trong DB (Invoice, Workers) vẫn còn sau mọi lần đồng bộ (vòng lặp dưới).
        foreach (var run in new[] { first, second, overlapping })
        {
            Assert.Equal(0, (int)run["revenueRows"]!);
            Assert.Equal(0, (int)run["staffRows"]!);
        }

        foreach (var _ in new[] { first, second, overlapping })
        {
            var nov = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
            Assert.Equal(20, (double?)Json.Kpi(nov, "teu")["value"]);
            Assert.Equal(15, (double?)Json.Kpi(nov, "boxes")["value"]);
            Assert.Equal(1, (double?)Json.Kpi(nov, "vessel_calls")["value"]);
            Assert.Equal(50, (double?)Json.Kpi(nov, "empty_ratio")["value"]);
            Assert.Equal(1_000_000, (double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/finance?{Nov}"), "revenue")["value"]);
            var operations = await bgd.GetObjectAsync($"/api/dashboard/operations?{Nov}");
            Assert.Equal(30, (double?)Json.Kpi(operations, "truck_turnaround")["value"]);
            Assert.Equal(3, (double?)Json.Kpi(operations, "dwell_time")["value"]);
            Assert.Equal(5, (double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/workforce?{Nov}"), "headcount")["value"]);
        }

        var dashboard = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
        Assert.False((bool)dashboard["simulated"]!);
        Assert.NotNull((string?)dashboard["lastSyncAt"]);
        Assert.All(Json.Objects(dashboard["reports"]), r => Assert.Equal("tos", (string?)r["source"]));
        Assert.Null((string?)Json.Kpi(dashboard, "teu")["targetSource"]);

        var status = await admin.GetObjectAsync("/api/sync/runs");
        Assert.Equal(3, Json.Objects(status["items"]).Count(r => (string?)r["status"] == "succeeded"));
        Assert.Equal((string?)Json.Objects(status["items"]).First()["finishedAt"], (string?)status["lastSuccessAt"]);
        Assert.NotNull((string?)(await bgd.GetObjectAsync("/api/meta"))["lastSyncAt"]);
    }

    [Fact]
    public async Task Second_sync_while_one_is_running_gets_409()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        factory.Tos.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var first = new ApiSession(factory);
        await first.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var second = new ApiSession(factory);
        await second.LoginAsync(Demo.Admin, factory.DemoPassword);

        var running = first.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" });
        await factory.Tos.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));

        using (var rejected = await second.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Problem(rejected, HttpStatusCode.Conflict, "sync_running");
        var during = await second.GetObjectAsync("/api/sync/runs");
        Assert.Equal("running", (string?)Json.Objects(during["items"]).Single()["status"]);

        factory.Tos.Gate.SetResult();
        using (var done = await running)
            await Expect.Status(done, HttpStatusCode.OK);

        // Khoá đã nhả: lần sau chạy được.
        factory.Tos.Gate = null;
        await SyncAsync(second, "2026-11-01", "2026-11-30");
    }

    [Fact]
    public async Task Manual_period_is_kept_when_syncing_again()
    {
        await using var factory = new TosSyncFactory();
        // Chuyến giáp tháng: làm hàng 30–31/10, rời cầu 01/11 → kỳ mặc định tháng 11.
        factory.Tos
            .Move("2026-10-30", "SHIPB2026", "DS", "4", 50)
            .Move("2026-10-31", "SHIPB2026", "LD", "2", 20)
            .Ship("SHIPB2026", atd: "2026-11-01 02:00", lastWork: "2026-10-31 23:00");
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var bgd = new ApiSession(factory); // admin không xem được màn số liệu
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        await SyncAsync(admin, "2026-09-01", "2026-11-30");

        Assert.Equal(120, await TeuAsync(bgd, Nov));
        Assert.Equal(0, await TeuAsync(bgd, Oct));

        using (var noReason = await admin.PutAsync("/api/sync/vessels/SHIPB2026/period", new { period = "2026-10", reason = " " }))
            await Expect.ValidationError(noReason, "reason");
        using (var tooFar = await admin.PutAsync("/api/sync/vessels/SHIPB2026/period", new { period = "2027-06", reason = "gõ nhầm năm" }))
            await Expect.ValidationError(tooFar, "period");
        using (var unknown = await admin.PutAsync("/api/sync/vessels/NOSHIP/period", new { period = "2026-10", reason = "không có chuyến" }))
            await Expect.Problem(unknown, HttpStatusCode.NotFound, "not_found");

        using (var put = await admin.PutAsync("/api/sync/vessels/SHIPB2026/period",
                   new { period = "2026-10", reason = "Làm hàng hoàn toàn trong tháng 10" }))
        {
            await Expect.Status(put, HttpStatusCode.OK);
            var visit = await Json.ReadObjectAsync(put);
            Assert.True((bool)visit["isManual"]!);
            Assert.Equal("2026-10", (string?)visit["period"]);
            Assert.Equal("2026-11", (string?)visit["defaultPeriod"]);
            Assert.Null(visit["teu"]); // quản trị hệ thống không xem được màn Sản lượng (contract v1.5, v1.9)
        }

        // TOS sửa số của chuyến, rồi đồng bộ lại: số mới vào, kỳ sửa tay vẫn giữ.
        factory.Tos.Move("2026-10-31", "SHIPB2026", "LD", "2", 5, op: "CMA");
        await SyncAsync(admin, "2026-09-01", "2026-11-30");

        var october = Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-10"))["items"]).Single();
        Assert.Equal("SHIPB2026", (string?)october["shipKey"]);
        Assert.True((bool)october["isManual"]!);
        Assert.Equal("2026-10", (string?)october["period"]);
        Assert.Equal("Làm hàng hoàn toàn trong tháng 10", (string?)october["manualReason"]);
        Assert.Equal(125, await TeuAsync(bgd, Oct));
        Assert.Equal(0, await TeuAsync(bgd, Nov));
        // Vẫn thấy chuyến ở tháng mặc định để biết nó đã bị chuyển đi.
        Assert.Single(Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]));

        using (var reset = await admin.PutAsync("/api/sync/vessels/SHIPB2026/period", new { period = (string?)null, reason = "Quay về theo ngày rời cầu" }))
            Assert.False((bool)(await Json.ReadObjectAsync(reset))["isManual"]!);
        Assert.Equal(125, await TeuAsync(bgd, Nov));

        var audit = await admin.GetObjectAsync("/api/admin/audit?action=vessel");
        Assert.Equal(2, Json.Objects(audit["items"]).Count());
    }

    [Fact]
    public async Task Failed_sync_keeps_the_previous_numbers()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var bgd = new ApiSession(factory); // admin không xem được màn số liệu
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        factory.Tos.Move("2026-11-11", "SHIPA2026", "DS", "2", 90);
        factory.Tos.FailVesselsWith = new InvalidOperationException("TOS mất kết nối, login 'sa' bảng QUAYJOB");
        using (var failed = await admin.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Problem(failed, HttpStatusCode.BadGateway, "sync_failed");

        Assert.Equal(10, await TeuAsync(bgd, Nov));
        var latest = Json.Objects((await admin.GetObjectAsync("/api/sync/runs"))["items"]).First();
        Assert.Equal("failed", (string?)latest["status"]);
        // Chỉ loại lỗi, không lộ message (contract v1.5); chi tiết nằm ở log máy chủ.
        Assert.Equal("Lỗi InvalidOperationException.", (string?)latest["error"]);
        var audit = Json.Objects((await admin.GetObjectAsync("/api/admin/audit?action=sync"))["items"]).First();
        Assert.DoesNotContain("QUAYJOB", (string?)audit["detail"]);
    }

    [Fact]
    public async Task Roro_units_and_tonnes_follow_the_vessel_period()
    {
        await using var factory = new TosSyncFactory();
        // 2 xe nhập ghi theo tấn (1,5 + 2), 1 xe buýt xuất ghi theo kg (8.900 kg = 8,9 tấn).
        factory.Tos.Roro.Add(new("2026-11-03".Day(), "RORO2026", "MOL", "DS", "1", 2, 3.5m, 0m));
        factory.Tos.Roro.Add(new("2026-11-03".Day(), "RORO2026", "MOL", "LD", "3", 1, 0m, 8900m));
        factory.Tos.Ship("RORO2026", atd: "2026-11-04 10:00");
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var bgd = new ApiSession(factory); // admin không xem được màn số liệu
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        // v1.7: RoRo là màn riêng; Sản lượng (module Container) không còn báo cáo RoRo.
        Assert.DoesNotContain(Json.ReportIds(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}")), id => id.StartsWith("tp_roro", StringComparison.Ordinal));
        var dashboard = await bgd.GetObjectAsync($"/api/dashboard/roro?{Nov}");
        Assert.Equal(3, (double?)Json.Kpi(dashboard, "roro_units")["value"]);
        Assert.Equal(12.4, (double)Json.Kpi(dashboard, "roro_tonnes")["value"]!, 6);
        Assert.Equal(1, (double?)Json.Kpi(dashboard, "roro_calls")["value"]);
        Assert.Equal(3, (double?)Json.Kpi(dashboard, "roro_units_per_call")["value"]);
        var units = Report(dashboard, "rr_units");
        Assert.Equal(3, MonthValue(units, "Thực hiện", 11));
        Assert.Null(MonthValue(units, "Thực hiện", 9)); // tháng chưa đồng bộ
        var mix = Json.Objects(Report(dashboard, "rr_mix")["groups"]).ToDictionary(g => (string)g["label"]!);
        Assert.Equal([("Nhập", 2.0), ("Xuất", 1.0)], Parts(mix["Số xe"]));
        Assert.Equal([("Nhập", 3.5), ("Xuất", 8.9)], Parts(mix["Khối lượng"]).Select(p => (p.Name, Math.Round(p.Value, 6))));
        var operators = Report(dashboard, "rr_operators");
        Assert.Equal(["MOL"], Json.Strings(operators["categories"]));
        Assert.Null(Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single()["roroUnits"]);
    }

    /// <summary>
    /// Hồi quy (đối chiếu TOS thật 17/12/2026): chuyến chỉ chở RoRo không có dòng container nào, phép nối trái lấy tổng nâng hạ ra NULL
    /// và màn Tổng quan, Khai thác trả 500 cho mọi kỳ. Chuyến đó vẫn được tính giờ nằm cầu, nhưng không vào năng suất container.
    /// </summary>
    [Fact]
    public async Task Roro_only_vessel_is_timed_without_container_moves()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Roro.Add(new("2026-11-03".Day(), "RORO2026", "MOL", "DS", "1", 2, 3.5m, 0m));
        factory.Tos.Ship("RORO2026", atd: "2026-11-04 10:00", berthed: "2026-11-03 10:00", ata: "2026-11-03 08:00", berth: "BERTH2")
            .Move("2026-11-05", "SHIPC2026", "DS", "2", 30)
            .Ship("SHIPC2026", atd: "2026-11-05 20:00", berthed: "2026-11-05 10:00", ata: "2026-11-05 10:00");
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        using (var overview = await bgd.GetAsync($"/api/dashboard/overview?{Nov}"))
            await Expect.Status(overview, HttpStatusCode.OK);
        var operations = await bgd.GetObjectAsync($"/api/dashboard/operations?{Nov}");
        Assert.Equal(3, (double?)Json.Kpi(operations, "bph")["value"]); // 30 nâng hạ / 10 giờ, chuyến RoRo không kéo về 0
        Assert.Equal(18, (double?)Json.Kpi(operations, "port_stay")["value"]); // (26 + 10) / 2 chuyến
        Assert.Equal(100.0 * (24 + 10) / (2 * 30 * 24), (double)Json.Kpi(operations, "berth_occupancy")["value"]!, 3);
    }

    [Theory]
    [InlineData("{\"from\":\"2026-13-01\"}", "from")]
    [InlineData("{\"from\":\"2026-11-30\",\"to\":\"2026-11-01\"}", "from")]
    [InlineData("{\"from\":\"2014-12-31\",\"to\":\"2015-01-31\"}", "from")]
    // (v1.14, review I6) Mốc 01/12/2024 kiểm trước độ dài 1.096 ngày: trước đây ca này báo `to` (quá dài). Với `to` không sau hôm nay,
    // khoảng bắt đầu từ 01/12/2024 chỉ quá 1.096 ngày từ 12/2027, nên lỗi độ dài chưa có ca test được với ngày thật.
    [InlineData("{\"from\":\"2020-01-01\",\"to\":\"2026-11-30\"}", "from")]
    [InlineData("{\"to\":\"2024-11-15\"}", "to")]
    [InlineData("{\"to\":\"2099-01-01\"}", "to")]
    public async Task Invalid_range_is_rejected_before_reading_tos(string body, string field)
    {
        await using var factory = new TosSyncFactory();
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/sync/tos")
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-XSRF-TOKEN", admin.XsrfToken);
        using var response = await admin.Http.SendAsync(request);
        await Expect.ValidationError(response, field);
        Assert.False(factory.Tos.Entered.Task.IsCompleted);
    }

    private static async Task<JsonObject> SyncAsync(ApiSession session, string from, string to)
    {
        using var response = await session.PostAsync("/api/sync/tos", new { from, to });
        await Expect.Status(response, HttpStatusCode.OK);
        var run = await Json.ReadObjectAsync(response);
        Assert.Equal("succeeded", (string?)run["status"]);
        return run;
    }

    private static async Task<double?> TeuAsync(ApiSession session, string period) =>
        (double?)Json.Kpi(await session.GetObjectAsync($"/api/dashboard/throughput?{period}"), "teu")["value"];

    private static List<(string Name, double Value)> Parts(JsonObject group) =>
        Json.Objects(group["parts"]).Select(p => ((string)p["name"]!, (double)p["value"]!)).ToList();

    private static JsonObject Report(JsonObject dashboard, string id) =>
        Json.Objects(dashboard["reports"]).Single(r => (string?)r["id"] == id);

    private static double? MonthValue(JsonObject report, string series, int month) =>
        (double?)Json.Objects(report["series"]).Single(s => (string?)s["name"] == series)["data"]![month - 1];
}

internal static class DayText
{
    public static DateOnly Day(this string value) => DateOnly.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
