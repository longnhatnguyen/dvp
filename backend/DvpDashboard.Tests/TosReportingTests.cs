using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace DvpDashboard.Tests;

/// <summary>
/// Số TOS trên dashboard (contract v1.6): so cùng kỳ, giới hạn kỳ, độ phủ đồng bộ, lỗi đồng bộ,
/// kỳ sửa tay ngoài ±3 tháng, số của chuyến theo quyền.
/// </summary>
public sealed class TosReportingTests
{
    private const string Nov = "periodType=month&year=2026&index=11";
    private const string Dec = "periodType=month&year=2026&index=12";

    /// <summary>Contract v1.6: không còn kế hoạch, <c>compare=plan</c> vẫn nhận nhưng trả số so cùng kỳ.</summary>
    [Fact]
    public async Task Plan_compare_is_served_as_same_period_last_year()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2025-11-10", "SHIPB2025", "DS", "2", 4)
            .Ship("SHIPB2025", atd: "2025-11-12 08:00")
            .Move("2026-11-10", "SHIPA2026", "DS", "2", 10)
            .Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2025-10-01", "2026-11-30");

        foreach (var compare in new[] { "plan", "yoy" })
        {
            var throughput = await bgd.GetObjectAsync($"/api/dashboard/throughput?periodType=month&year=2026&index=11&compare={compare}");
            Assert.Equal("yoy", (string?)throughput["compare"]);
            Assert.Equal("Cùng kỳ 2025", (string?)throughput["compareLabel"]);
            var teu = Json.Kpi(throughput, "teu");
            Assert.Equal(10, (double?)teu["value"]);
            Assert.Equal(4, (double?)teu["previous"]);
            Assert.Null((double?)teu["target"]);
            Assert.Equal("none", (string?)teu["status"]);
            Assert.Equal(4, CompareSeries(Report(throughput, "tp_monthly")).ElementAt(10));
        }
    }

    /// <summary>Năm trước chưa đồng bộ: "cùng kỳ" là chưa có (null), không phải 0.</summary>
    [Fact]
    public async Task Previous_year_not_synced_has_no_previous_number()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        var teu = Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu");
        Assert.Equal(10, (double?)teu["value"]);
        Assert.Null((double?)teu["previous"]);
    }

    [Fact]
    public async Task Reporting_period_reaches_the_last_synced_day()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-12-05", "SHIPD2026", "DS", "2", 10)
            .Move("2026-12-06", "SHIPD2026", "LD", "4", 3)
            .Ship("SHIPD2026", atd: "2026-12-06 20:00")
            .Invoice("2026-12-05", 1_600_000);
        var (admin, bgd) = await SessionsAsync(factory);

        // Chưa đồng bộ: kỳ chọn được tới hôm nay, từ tháng đầu sau ngày đồng bộ mặc định (01/12/2024), mọi số trống.
        var before = await bgd.GetObjectAsync("/api/meta");
        Assert.Equal(TosRules.TodayInVietnam(TimeProvider.System).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            (string?)before["dataEnd"]);
        Assert.Equal("2025-01-01", (string?)before["dataStart"]);
        Assert.False((bool)before["simulated"]!);
        Assert.Null((double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu")["value"]);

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
        Assert.False((bool)finance["simulated"]!);
        Assert.Equal(1_600_000, (double?)Json.Kpi(finance, "revenue")["value"]);
        Assert.Equal(100_000, (double?)Json.Kpi(finance, "revenue_per_teu")["value"]);

        foreach (var tab in new[] { "overview", "operations", "workforce" })
        {
            using var response = await bgd.GetAsync($"/api/dashboard/{tab}?{Dec}");
            await Expect.Status(response, HttpStatusCode.OK);
        }
    }

    /// <summary>
    /// Quý và năm lũy kế tới ngày cuối đã đồng bộ: số của kỳ bằng tổng các tháng đã có, không lệch vì tháng chưa tới
    /// (contract v1.6 mục 8).
    /// </summary>
    [Fact]
    public async Task Quarter_and_year_to_date_equal_the_sum_of_their_months()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-01-10", "SHIPJ2026", "DS", "2", 7).Ship("SHIPJ2026", atd: "2026-01-12 08:00")
            .Move("2026-10-10", "SHIPO2026", "DS", "2", 10).Ship("SHIPO2026", atd: "2026-10-12 08:00")
            .Move("2026-11-10", "SHIPN2026", "DS", "4", 5).Ship("SHIPN2026", atd: "2026-11-12 08:00")
            .Invoice("2026-01-10", 700).Invoice("2026-10-10", 1_000).Invoice("2026-11-10", 500);
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2025-12-01", "2026-11-30");

        var q4 = await bgd.GetObjectAsync("/api/dashboard/finance?periodType=quarter&year=2026&index=4");
        var year = await bgd.GetObjectAsync("/api/dashboard/finance?periodType=year&year=2026");
        Assert.Equal("2026-11-30", (string?)q4["period"]!["end"]);
        Assert.True((bool)q4["period"]!["partial"]!);
        Assert.Equal(1_500, (double?)Json.Kpi(q4, "revenue")["value"]);
        Assert.Equal(2_200, (double?)Json.Kpi(year, "revenue")["value"]);
        Assert.Equal(2_200, Json.Objects(Report(year, "fn_revenue")["series"]).First()["data"]!.AsArray().Sum(v => (double?)v ?? 0));
        // revenue_per_teu của kỳ = tổng doanh thu / tổng TEU, không phải bình quân các tháng.
        Assert.Equal(1_500 / 20.0, (double?)Json.Kpi(q4, "revenue_per_teu")["value"]);

        var throughputYear = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=year&year=2026");
        Assert.Equal(27, (double?)Json.Kpi(throughputYear, "teu")["value"]);
    }

    /// <summary>Contract v1.6 mục 8, "Độ phủ": số của 1 tháng chỉ có khi đã đồng bộ liền từ đầu tháng liền trước tới hết kỳ.</summary>
    [Fact]
    public async Task Month_synced_only_in_part_has_no_number_until_fully_covered()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-11-10", "SHIPA2026", "DS", "2", 10)
            .Move("2026-11-20", "SHIPA2026", "LD", "2", 5)
            .Ship("SHIPA2026", atd: "2026-11-21 08:00");
        var (admin, bgd) = await SessionsAsync(factory);

        await SyncAsync(admin, "2026-10-01", "2026-11-15");
        await SyncAsync(admin, "2026-11-20", "2026-11-30"); // ngày cuối đã đồng bộ là 30/11, nhưng còn khe 16–19/11
        var half = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
        Assert.Null((double?)Json.Kpi(half, "teu")["value"]);
        Assert.Null(MonthValue(Report(half, "tp_monthly"), "Thực hiện", 11));

        await SyncAsync(admin, "2026-11-16", "2026-11-19");
        Assert.Equal(15, (double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu")["value"]);
    }

    /// <summary>Khe đúng 1 ngày cũng là chưa phủ (biên của <c>SyncCoverage.Covers</c>).</summary>
    [Fact]
    public async Task One_missing_day_leaves_the_month_without_a_number()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);

        await SyncAsync(admin, "2026-10-01", "2026-11-14");
        await SyncAsync(admin, "2026-11-16", "2026-11-30");
        Assert.Null((double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu")["value"]);

        await SyncAsync(admin, "2026-11-15", "2026-11-15");
        Assert.Equal(10, (double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu")["value"]);
    }

    /// <summary>
    /// Đồng bộ trọn tháng 11 mà chưa đồng bộ tháng 10: chưa có số. Chuyến rời cảng đầu tháng 11 có thể làm hàng từ cuối tháng 10,
    /// nên số tháng 11 chỉ đủ khi đã đồng bộ từ đầu tháng liền trước (<c>TosRules.CoverageStart</c>).
    /// </summary>
    [Fact]
    public async Task Month_needs_the_previous_month_synced_too()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-10-31", "SHIPA2026", "DS", "2", 6)
            .Move("2026-11-01", "SHIPA2026", "LD", "2", 4)
            .Ship("SHIPA2026", atd: "2026-11-01 08:00");
        var (admin, bgd) = await SessionsAsync(factory);

        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Null((double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu")["value"]);

        await SyncAsync(admin, "2026-10-01", "2026-10-31");
        Assert.Equal(10, (double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}"), "teu")["value"]);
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

        // Quản trị hệ thống có data.sync nhưng không xem được màn Sản lượng.
        var hidden = Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single();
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
        var visible = Json.Objects((await operatorSession.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single();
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

    /// <summary>Lỗi SQL thật (kể cả khi bị bọc trong exception khác): chỉ giữ mã lỗi, không giữ thông điệp có tên bảng/cột.</summary>
    [Fact]
    public async Task Sql_errors_keep_only_the_error_number()
    {
        var sql = await Assert.ThrowsAsync<SqlException>(async () =>
        {
            await using var connection = new SqlConnection(TestDatabase.ConnectionString("master"));
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT SECRET_COL FROM dbo.SECRET_QUAYJOB";
            await command.ExecuteScalarAsync();
        });
        Assert.Contains("SECRET_QUAYJOB", sql.Message); // đối chứng: thông điệp gốc có chứa thứ không được lộ

        Assert.Equal($"Lỗi SQL Server (mã {sql.Number}).", TosSynchronizer.SafeError(sql));
        var wrapped = TosSynchronizer.SafeError(new InvalidOperationException("bọc ngoài", sql));
        Assert.Equal($"Lỗi SQL Server (mã {sql.Number}).", wrapped);
        Assert.DoesNotContain("SECRET", wrapped);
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
        await api.CreateRoleAsync("Điều độ dữ liệu", [Rbac.DataSync, .. Rbac.LeavesOf("container.tp_"), .. Rbac.LeavesOf("roro.")]);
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

    private static IEnumerable<double?> CompareSeries(JsonObject report) =>
        Json.Objects(report["series"]).Single(s => (string?)s["role"] == "compare")["data"]!.AsArray().Select(v => (double?)v);

    private static double? MonthValue(JsonObject report, string series, int month) =>
        (double?)Json.Objects(report["series"]).Single(s => (string?)s["name"] == series)["data"]![month - 1];
}
