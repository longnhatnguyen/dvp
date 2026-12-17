using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Data.Tos;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Số TOS trên dashboard sau review phase 2 (contract v1.5): cảnh báo, giới hạn kỳ, độ phủ đồng bộ, lỗi đồng bộ,
/// kỳ sửa tay ngoài ±3 tháng, số của chuyến theo quyền.
/// </summary>
public sealed class TosReportingTests
{
    private const string Nov = "periodType=month&year=2026&index=11&compare=plan";
    private const string Dec = "periodType=month&year=2026&index=12&compare=plan";

    [Fact]
    public async Task Synced_kpis_do_not_raise_alerts_against_the_mock_plan()
    {
        await using var factory = new TosSyncFactory();
        // 10 TEU thật so với kế hoạch mock hàng chục nghìn TEU: trước v1.5 ra cảnh báo nghiêm trọng vô nghĩa.
        factory.Tos
            .Move("2026-11-10", "SHIPA2026", "DS", "2", 10)
            .Move("2026-11-10", "SHIPA2026", "LD", "2", 10, fullEmpty: "E")
            .Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        var alerts = Json.Alerts(await bgd.GetObjectAsync($"/api/dashboard/overview?{Nov}"));
        Assert.DoesNotContain(alerts, a => (string?)a["kpiCode"] is "teu" or "vessel_calls");
        Assert.All(alerts, a => Assert.Contains((string?)a["source"], new[] { "tos", "mock" }));
        // Cảnh báo khu bãi (mock) vẫn còn, ghi rõ là mock.
        Assert.Contains(alerts, a => (string?)a["reportId"] == "op_yard" && (string?)a["source"] == "mock");
        Assert.All(alerts.Where(a => (string?)a["kpiCode"] is "teu" or "vessel_calls" or "boxes" or "teu_per_call" or "empty_ratio"),
            a => Assert.Equal("tos", (string?)a["source"]));
    }

    [Fact]
    public async Task Synced_kpis_compared_with_the_mock_plan_have_no_status()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-11-10", "SHIPA2026", "DS", "2", 10)
            .Move("2026-11-10", "SHIPA2026", "LD", "2", 10, fullEmpty: "E")
            .Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        var throughput = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
        foreach (var code in new[] { "teu", "vessel_calls" })
        {
            var kpi = Json.Kpi(throughput, code);
            Assert.Equal("tos", (string?)kpi["source"]);
            Assert.Equal("mock", (string?)kpi["targetSource"]);
            Assert.NotNull((double?)kpi["target"]); // vẫn trả kế hoạch để hiện kèm nhãn mock
            Assert.True(kpi.ContainsKey("status"));
            Assert.Null(kpi["status"]);
        }
        // Chỉ tiêu cố định không phải mock: KPI TOS vẫn được đánh giá (50% rỗng, khác "none").
        var empty = Json.Kpi(throughput, "empty_ratio");
        Assert.Equal("fixed", (string?)empty["targetSource"]);
        Assert.NotNull((string?)empty["status"]);
        // KPI mock so với kế hoạch mock vẫn có status như cũ.
        Assert.NotNull((string?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/finance?{Nov}"), "revenue")["status"]);
    }

    [Fact]
    public async Task Reporting_period_reaches_the_last_synced_day_and_mock_tabs_return_empty()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-12-05", "SHIPD2026", "DS", "2", 10)
            .Move("2026-12-06", "SHIPD2026", "LD", "4", 3)
            .Ship("SHIPD2026", atd: "2026-12-06 20:00");
        var (admin, bgd) = await SessionsAsync(factory);

        Assert.Equal("2026-11-30", (string?)(await bgd.GetObjectAsync("/api/meta"))["dataEnd"]);
        using (var beforeSync = await bgd.GetAsync($"/api/dashboard/throughput?{Dec}"))
            await Expect.ValidationError(beforeSync, "index");

        await SyncAsync(admin, "2026-11-01", "2026-12-17");

        var meta = await bgd.GetObjectAsync("/api/meta");
        Assert.Equal("2026-12-17", (string?)meta["dataEnd"]);
        Assert.Equal(12, (int)meta["defaultPeriod"]!["index"]!);
        Assert.True((bool)meta["defaultPeriod"]!["partial"]!);

        var throughput = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Dec}");
        Assert.Equal("2026-12-17", (string?)throughput["dataAsOf"]);
        Assert.Equal("2026-12-17", (string?)throughput["period"]!["end"]);
        Assert.Equal(16, (double?)Json.Kpi(throughput, "teu")["value"]);
        Assert.Equal(16, MonthValue(Report(throughput, "tp_monthly"), "Thực hiện", 12));

        var finance = await bgd.GetObjectAsync($"/api/dashboard/finance?{Dec}");
        Assert.True((bool)finance["simulated"]!);
        Assert.All(Json.Objects(finance["kpis"]), k => Assert.Null((double?)k["value"]));
        Assert.All(Json.Objects(finance["reports"]).Where(r => (int?)r["categories"]?.AsArray().Count == 12),
            r => Assert.All(Json.Objects(r["series"]).Where(s => (string?)s["role"] is "actual" or "part"),
                s => Assert.Null((double?)s["data"]![11])));
        // Báo cáo theo kỳ (thác nước, xếp hạng) không có điểm nào, không phải các điểm 0.
        Assert.All(Json.Objects(finance["reports"]).Where(r => (string?)r["kind"] is "waterfall" or "hbar"),
            r => Assert.All(Json.Objects(r["series"]), s => Assert.Empty(s["data"]!.AsArray())));

        foreach (var tab in new[] { "overview", "operations", "workforce" })
        {
            using var response = await bgd.GetAsync($"/api/dashboard/{tab}?{Dec}");
            await Expect.Status(response, HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Month_synced_only_in_part_has_no_number_until_fully_covered()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-11-10", "SHIPA2026", "DS", "2", 10)
            .Move("2026-11-20", "SHIPA2026", "LD", "2", 5)
            .Ship("SHIPA2026", atd: "2026-11-21 08:00");
        var (admin, bgd) = await SessionsAsync(factory);

        await SyncAsync(admin, "2026-11-01", "2026-11-15");
        var half = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
        Assert.Null((double?)Json.Kpi(half, "teu")["value"]);
        Assert.Null(MonthValue(Report(half, "tp_monthly"), "Thực hiện", 11));

        await SyncAsync(admin, "2026-11-16", "2026-11-30");
        Assert.Equal(15, (double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu")["value"]);
    }

    [Fact]
    public async Task Manual_period_may_move_to_any_month_the_ship_worked_in()
    {
        await using var factory = new TosSyncFactory();
        // Như chuyến thật SLAN20241231233805: ATD ghi nhầm sang 12/2025, làm hàng 02/01–04/02/2025.
        factory.Tos
            .Move("2025-01-02", "SLAN20241231233805", "DS", "2", 30)
            .Move("2025-02-04", "SLAN20241231233805", "LD", "2", 20)
            .Ship("SLAN20241231233805", atd: "2025-12-31 10:00", lastWork: "2025-02-04 18:00");
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2025-01-01", "2025-02-28");

        const string path = "/api/sync/vessels/SLAN20241231233805/period";
        using (var workMonth = await admin.PutAsync(path, new { period = "2025-01", reason = "ATD trên TOS ghi nhầm năm" }))
        {
            await Expect.Status(workMonth, HttpStatusCode.OK);
            var visit = await Json.ReadObjectAsync(workMonth);
            Assert.Equal("2025-12", (string?)visit["defaultPeriod"]);
            Assert.Equal("2025-01", (string?)visit["period"]);
        }
        using (var lastWorkMonth = await admin.PutAsync(path, new { period = "2025-02", reason = "Ghi theo tháng làm hàng cuối" }))
            await Expect.Status(lastWorkMonth, HttpStatusCode.OK);
        using (var nearDefault = await admin.PutAsync(path, new { period = "2025-09", reason = "Cách kỳ mặc định 3 tháng" }))
            await Expect.Status(nearDefault, HttpStatusCode.OK);
        using (var neither = await admin.PutAsync(path, new { period = "2025-05", reason = "Không làm hàng, xa kỳ mặc định" }))
            await Expect.ValidationError(neither, "period");
    }

    [Fact]
    public async Task Vessel_numbers_are_returned_only_to_callers_who_see_the_throughput_tab()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "4", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        factory.Tos.Roro.Add(new("2026-11-10".Day(), "SHIPA2026", "MOL", "DS", "1", 2, 3.5m, 0m));
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        // Quản trị hệ thống có data:sync nhưng không có tab:throughput.
        var hidden = Json.Objects(await admin.GetArrayAsync("/api/sync/vessels?month=2026-11")).Single();
        Assert.Equal("SHIPA2026", (string?)hidden["shipKey"]);
        Assert.Equal("MSC", (string?)hidden["operator"]);
        Assert.Equal("2026-11", (string?)hidden["period"]);
        foreach (var field in new[] { "teu", "boxes", "roroUnits", "roroTonnes" })
        {
            Assert.True(hidden.ContainsKey(field));
            Assert.Null(hidden[field]);
        }
        using (var put = await admin.PutAsync("/api/sync/vessels/SHIPA2026/period", new { period = "2026-10", reason = "Thử quyền xem số" }))
            Assert.Null((await Json.ReadObjectAsync(put))["teu"]);

        var operatorSession = await SyncOperatorAsync(factory);
        var visible = Json.Objects(await operatorSession.GetArrayAsync("/api/sync/vessels?month=2026-11")).Single();
        Assert.Equal(20, (int)visible["teu"]!);
        Assert.Equal(10, (int)visible["boxes"]!);
        Assert.Equal(2, (int)visible["roroUnits"]!);
        Assert.Equal(3.5, (double)visible["roroTonnes"]!);
        using (var put = await operatorSession.PutAsync("/api/sync/vessels/SHIPA2026/period", new { period = (string?)null, reason = "Về mặc định" }))
            Assert.Equal(20, (int)(await Json.ReadObjectAsync(put))["teu"]!);
    }

    [Fact]
    public async Task Missing_tos_connection_is_recorded_without_configuration_details()
    {
        // Factory thường: TOS thật, chuỗi kết nối bị đè thành rỗng.
        await using var factory = new DvpApiFactory();
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);

        using (var failed = await admin.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Problem(failed, HttpStatusCode.BadGateway, "sync_failed");

        var latest = Json.Objects((await admin.GetObjectAsync("/api/sync/runs"))["items"]).First();
        Assert.Equal("Chưa cấu hình kết nối TOS.", (string?)latest["error"]);
        var audit = Json.Objects((await admin.GetObjectAsync("/api/admin/audit?action=sync"))["items"]).First();
        Assert.Contains("Chưa cấu hình kết nối TOS.", (string?)audit["detail"]);
        Assert.DoesNotContain("ConnectionStrings", (string?)audit["detail"]);
    }

    [Fact]
    public void Sync_errors_keep_only_the_error_kind()
    {
        Assert.Equal("Quá thời gian chờ khi đồng bộ.", TosSynchronizer.SafeError(new OperationCanceledException()));
        Assert.Equal("Chưa cấu hình kết nối TOS.", TosSynchronizer.SafeError(new TosNotConfiguredException("ConnectionStrings:Tos")));
        var generic = TosSynchronizer.SafeError(new InvalidOperationException("Invalid column name 'SECRET_COL' in dbo.QUAYJOB, login 'sa'"));
        Assert.Equal("Lỗi InvalidOperationException.", generic);
    }

    [Fact]
    public async Task Only_to_before_the_default_from_syncs_from_the_start_of_that_month()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-09-10", "SHIPS2026", "DS", "2", 10).Ship("SHIPS2026", atd: "2026-09-11 08:00");
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-11-01", "2026-11-30"); // `from` mặc định sau lần này: 01/10/2026

        using var response = await admin.PostAsync("/api/sync/tos", new { to = "2026-09-15" });
        await Expect.Status(response, HttpStatusCode.OK);
        var run = await Json.ReadObjectAsync(response);
        Assert.Equal("2026-09-01", (string?)run["from"]);
        Assert.Equal("2026-09-15", (string?)run["to"]);
        Assert.Equal(1, (int)run["containerRows"]!);
    }

    private static async Task<(ApiSession Admin, ApiSession Bgd)> SessionsAsync(DvpApiFactory factory)
    {
        var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        var bgd = new ApiSession(factory); // admin không xem được màn số liệu
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        return (admin, bgd);
    }

    /// <summary>Người vừa đồng bộ được vừa xem được màn Sản lượng: vai trò tạo trong test.</summary>
    private static async Task<ApiSession> SyncOperatorAsync(DvpApiFactory factory)
    {
        var api = await AdminApi.LoginAsync(factory);
        await api.CreateRoleAsync("Điều độ dữ liệu", "data:sync", "tab:throughput");
        var (_, temporary, _) = await api.CreateUserAsync("dieudo", null, "Điều độ dữ liệu");
        return (await AdminApi.ActivateAsync(factory, "dieudo", temporary)).Session;
    }

    private static async Task SyncAsync(ApiSession session, string from, string to)
    {
        using var response = await session.PostAsync("/api/sync/tos", new { from, to });
        await Expect.Status(response, HttpStatusCode.OK);
        Assert.Equal("succeeded", (string?)(await Json.ReadObjectAsync(response))["status"]);
    }

    private static JsonObject Report(JsonObject dashboard, string id) =>
        Json.Objects(dashboard["reports"]).Single(r => (string?)r["id"] == id);

    private static double? MonthValue(JsonObject report, string series, int month) =>
        (double?)Json.Objects(report["series"]).Single(s => (string?)s["name"] == series)["data"]![month - 1];
}
