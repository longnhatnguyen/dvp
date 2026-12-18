using System.Net;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Tests;

/// <summary>
/// Đồng bộ chép dòng thô (contract v1.14 mục 12.1 "Cách chép"): dòng TOS xoá trong khoảng, dòng sửa muộn ngoài khoảng, ATD nhập muộn,
/// lỗi giữa chừng, ShipKey khác hoa thường. TOS giả trả dòng thô như TOS thật; số kiểm qua API dashboard và bản chép trong DB.
/// </summary>
public sealed class TosRawSyncTests
{
    private const string Nov = "periodType=month&year=2026&index=11&compare=plan";
    private const string Dec = "periodType=month&year=2026&index=12&compare=plan";

    [Fact]
    public async Task Rows_deleted_or_edited_in_tos_inside_the_range_follow_tos()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        Assert.Equal(10, await TeuAsync(bgd, Nov));
        // Lần đầu chép từ 01/12/2024 dù khoảng xin bắt đầu 01/10/2026.
        Assert.Contains(factory.Tos.Reads, r => r.Table == TosRawTables.QuayJob && r.From == new DateTime(2024, 12, 1));

        factory.Tos.QuayJobs.RemoveRange(0, 3);
        // Sửa tại chỗ (cùng khoá, cùng ngày, update_time đứng yên): bước (a) so từng dòng nên vẫn ghi lại.
        factory.Tos.QuayJobs[0].IsoSztp = "42G1";
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        Assert.Equal(8, await TeuAsync(bgd, Nov));
        Assert.Equal(7, await RawCountAsync(factory, "QUAYJOB"));
    }

    [Fact]
    public async Task Late_edit_outside_the_range_recomputes_both_the_old_and_the_new_day()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00")
            .Trucks("2026-11-10", 2, 60m);
        var started = tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        Assert.Equal(10, await DayTeuAsync(bgd, "2026-11-10"));

        // TOS sửa sau lần đồng bộ: 4 cont chuyển sang 12/11, 1 cont sang ngày trước 12/2024 (ra khỏi bản chép), 1 lượt xe sang 13/11.
        // Một cont khác bị sửa sang 11/11 mà update_time đứng yên (sửa bằng đường khác): bước (b) không thấy được.
        var edited = started.AddHours(1);
        foreach (var row in tos.QuayJobs.Take(4)) (row.Fdate, row.UpdateTime) = (new DateTime(2026, 11, 12, 12, 0, 0), edited);
        (tos.QuayJobs[4].Fdate, tos.QuayJobs[4].UpdateTime) = (new DateTime(2024, 11, 30, 12, 0, 0), edited);
        tos.QuayJobs[5].Fdate = new DateTime(2026, 11, 11, 12, 0, 0);
        var truck = tos.Gates[0];
        (truck.TimeIn, truck.TimeOut, truck.UpdateTime) = (new DateTime(2026, 11, 13, 8, 0, 0), new DateTime(2026, 11, 13, 9, 0, 0), edited);
        tos.Now = started.AddHours(2);

        // Khoảng chỉ có 01/12: mọi thay đổi trên đều nằm ngoài khoảng.
        await SyncAsync(admin, "2026-12-01", "2026-12-01");
        Assert.Contains(tos.Reads, r => r.Table == TosRawTables.QuayJob && r.ChangedAfter == started - TosRawCopy.Overlap);
        Assert.Equal(5, await DayTeuAsync(bgd, "2026-11-10")); // 10 − 4 − 1; cont sửa "lặng lẽ" vẫn ở ngày cũ
        Assert.Equal(0, await DayTeuAsync(bgd, "2026-11-11"));
        Assert.Equal(4, await DayTeuAsync(bgd, "2026-11-12"));
        Assert.Equal(9, await RawCountAsync(factory, "QUAYJOB"));
        var operations = await bgd.GetObjectAsync("/api/dashboard/operations?periodType=day&date=2026-11-13");
        Assert.Equal(60, (double?)Json.Kpi(operations, "truck_turnaround")["value"]);

        // Lần chạy có khoảng chứa ngày đó thì bắt được cả dòng sửa lặng lẽ (giới hạn đã biết của contract v1.14).
        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Equal(4, await DayTeuAsync(bgd, "2026-11-10"));
        Assert.Equal(1, await DayTeuAsync(bgd, "2026-11-11"));
        Assert.Equal(9, await TeuAsync(bgd, Nov));
    }

    /// <summary>
    /// Kịch bản F1 (review v1.13): chuyến làm hàng xong 30/11, chưa có ATD; TOS nhập ATD 01/12 sau lần đồng bộ. Lấy lại 1 ngày thì khoảng
    /// không còn chứa 30/11, nhưng dòng VESSEL_SCHEDULE đổi nên kỳ ghi nhận vẫn tính lại sang 12/2026. Kỳ sửa tay vẫn giữ.
    /// </summary>
    [Fact]
    public async Task Late_atd_moves_the_vessel_period_even_with_one_day_lookback()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-30", "SHIPF2026", "DS", "2", 10).Ship("SHIPF2026", atd: null)
            .Move("2026-11-29", "SHIPM2026", "DS", "2", 5).Ship("SHIPM2026", atd: null);
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-12-01");
        Assert.Equal(15, await TeuAsync(bgd, Nov));
        using (var put = await admin.PutAsync("/api/sync/vessels/SHIPM2026/period", new { period = "2026-10", reason = "Ghi về tháng 10" }))
            await Expect.Status(put, HttpStatusCode.OK);

        tos.Vessels.Single(v => v.ShipKey == "SHIPF2026").Atd = new DateTime(2026, 12, 1, 8, 0, 0);
        tos.Vessels.Single(v => v.ShipKey == "SHIPM2026").Atd = new DateTime(2026, 12, 2, 8, 0, 0);
        using (var schedule = await admin.PutAsync("/api/sync/schedule", new { enabled = false, intervalHours = 2, lookbackDays = 1 }))
            await Expect.Status(schedule, HttpStatusCode.OK);
        using (var response = await admin.PostAsync("/api/sync/tos", new { }))
        {
            await Expect.Status(response, HttpStatusCode.OK);
            var run = await Json.ReadObjectAsync(response);
            Assert.Equal("2026-12-01", (string?)run["from"]); // min(hôm nay − 1, ngày cuối đã đồng bộ): 30/11 ngoài khoảng
        }

        var december = Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-12"))["items"])
            .ToDictionary(v => (string)v["shipKey"]!);
        Assert.Equal("2026-12", (string?)december["SHIPF2026"]["period"]);
        Assert.Equal("2026-12", (string?)december["SHIPM2026"]["defaultPeriod"]);
        Assert.True((bool)december["SHIPM2026"]["isManual"]!);
        Assert.Equal("2026-10", (string?)december["SHIPM2026"]["period"]);
        Assert.Equal(10, await TeuAsync(bgd, Dec));
        Assert.Equal(0, await TeuAsync(bgd, Nov));
    }

    /// <summary>Lỗi khi đang ghi (TOS trả 2 dòng trùng khoá): rollback cả bản chép lẫn số tổng hợp; sửa xong chạy lại thì đủ.</summary>
    [Fact]
    public async Task Failure_while_writing_keeps_the_raw_copy_and_the_numbers()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        tos.Move("2026-11-11", "SHIPA2026", "DS", "2", 5);
        var duplicate = new FakeQuayJob { Id = tos.QuayJobs[0].Id, Fdate = new DateTime(2026, 11, 11, 13, 0, 0), ShipKey = "SHIPA2026", JobType = "DS" };
        tos.QuayJobs.Add(duplicate);
        using (var failed = await admin.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Problem(failed, HttpStatusCode.BadGateway, "sync_failed");
        var latest = Json.Objects((await admin.GetObjectAsync("/api/sync/runs"))["items"]).First();
        Assert.Equal("Lỗi SQL Server (mã 2627).", (string?)latest["error"]);
        Assert.Equal(10, await TeuAsync(bgd, Nov));
        Assert.Equal(10, await RawCountAsync(factory, "QUAYJOB"));

        tos.QuayJobs.Remove(duplicate);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Equal(15, await TeuAsync(bgd, Nov));
    }

    /// <summary>Collation của TOS: ShipKey khác hoa thường, có khoảng trắng cuối vẫn là 1 chuyến, nối được lịch tàu như trên TOS.</summary>
    [Fact]
    public async Task Ship_keys_differing_in_case_or_trailing_spaces_are_one_vessel()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "shipc2026 ", "DS", "2", 3).Move("2026-11-10", "SHIPC2026", "DS", "2", 2)
            .Move("2026-11-11", "ShipC2026", "LD", "4", 1)
            .Ship("ShipC2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        var vessel = Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single();
        Assert.Equal("SHIPC2026", (string?)vessel["shipKey"]);
        Assert.NotNull((string?)vessel["atd"]);
        var nov = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
        Assert.Equal(7, (double?)Json.Kpi(nov, "teu")["value"]);
        Assert.Equal(1, (double?)Json.Kpi(nov, "vessel_calls")["value"]);
    }

    /// <summary>Danh mục cột của bộ chép (<see cref="TosRawTables"/>) khớp bảng EF sinh migration: lệch là SqlBulkCopy hỏng ở lần chạy đầu.</summary>
    [Fact]
    public void Raw_table_catalog_matches_the_ef_model()
    {
        using var db = new PortDbContext(new DbContextOptionsBuilder<PortDbContext>().UseSqlServer("Server=.;Database=model-only").Options);
        foreach (var table in TosRawTables.All)
        {
            var entity = db.Model.GetEntityTypes().Single(e => e.GetTableName() == table.Name && e.GetSchema() == TosRawTables.Schema);
            Assert.Equal(table.Columns.Order(StringComparer.Ordinal), entity.GetProperties().Select(p => p.GetColumnName()).Order(StringComparer.Ordinal));
            Assert.Equal([table.Key], entity.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName()));
        }
    }

    private static async Task<(ApiSession Admin, ApiSession Bgd)> SessionsAsync(TosSyncFactory factory)
    {
        var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        var bgd = new ApiSession(factory); // admin không xem được màn số liệu
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        return (admin, bgd);
    }

    private static async Task SyncAsync(ApiSession session, string from, string to)
    {
        using var response = await session.PostAsync("/api/sync/tos", new { from, to });
        await Expect.Status(response, HttpStatusCode.OK);
        Assert.Equal("succeeded", (string?)(await Json.ReadObjectAsync(response))["status"]);
    }

    private static async Task<double?> TeuAsync(ApiSession session, string period) =>
        (double?)Json.Kpi(await session.GetObjectAsync($"/api/dashboard/throughput?{period}"), "teu")["value"];

    private static Task<double?> DayTeuAsync(ApiSession session, string day) => TeuAsync(session, $"periodType=day&date={day}");

    private static async Task<int> RawCountAsync(DvpApiFactory factory, string table)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString(factory.DatabaseName));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        // Tên bảng là hằng trong test.
        command.CommandText = $"SELECT COUNT(*) FROM tos.[{table}];";
        return (int)(await command.ExecuteScalarAsync())!;
    }
}
