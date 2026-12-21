using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Migrations.Port;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Shared;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc v1.19 mục 20.7 #1 (migration Auth), #5 (kế hoạch), #7 (chép thô).</summary>
public sealed class OpsV119Tests
{
    /// <summary>#5: kế hoạch phân bổ đều theo ngày cho khoảng cắt ngang 2 tháng; thiếu 1 tháng → null; % hoàn thành.</summary>
    [Fact]
    public async Task Plan_is_spread_by_day_across_months_and_null_when_a_month_is_missing()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-30", "SHIPX2026", "DS", "2", 10)
            .Ship("SHIPX2026", atd: "2026-12-01 08:00", berthed: "2026-11-30 06:00");
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using (var sync = await admin.PostAsync("/api/sync/tos", new { from = "2026-10-01", to = "2026-12-06" }))
            await Expect.Status(sync, HttpStatusCode.OK);
        var months = new decimal?[12];
        months[10] = 300; // T11: 10 TEU/ngày
        months[11] = 310; // T12: 10 TEU/ngày
        await OpsLiveFixture.PutTargetsAsync(admin, new { year = 2026, plans = new Dictionary<string, decimal?[]> { ["container_teu_plan"] = months } });

        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        // Tuần ISO 49/2026 = 30/11 (thứ Hai) – 06/12: 300 × 1/30 + 310 × 6/31 = 70.
        var week = await bgd.GetObjectAsync("/api/dashboard/opc_period?periodType=week&year=2026&index=49");
        Assert.Equal(70, (double?)Json.Kpi(week, "teu_plan")["value"]);
        Assert.Equal(10, (double?)Json.Kpi(week, "teu")["value"]);
        Assert.Equal(Math.Round(10.0 / 70 * 100, 4), (double?)Json.Kpi(week, "teu_plan_pct")["value"]);
        Assert.Equal("opc_period", (string?)Json.Kpi(week, "teu")["tab"]);
        var plan = Json.Objects(week["reports"]).Single(r => (string?)r["id"] == "opc_pd_plan");
        Assert.Equal("plan-vs-actual", (string?)plan["kind"]);
        Assert.Equal(["actual", "plan", "ratio"], Json.Objects(plan["series"]).Select(s => (string)s["role"]!));

        // 29/11 – 02/12: 300 × 2/30 + 310 × 2/31 = 40; TEU 10 → 25%.
        var custom = await bgd.GetObjectAsync("/api/dashboard/opc_period?periodType=custom&from=2026-11-29&to=2026-12-02");
        Assert.Equal(40, (double?)Json.Kpi(custom, "teu_plan")["value"]);
        Assert.Equal(25, (double?)Json.Kpi(custom, "teu_plan_pct")["value"]);

        // Chạm tháng 10 chưa nhập kế hoạch → null cả kế hoạch lẫn %.
        var missing = await bgd.GetObjectAsync("/api/dashboard/opc_period?periodType=custom&from=2026-10-30&to=2026-11-02");
        Assert.Null((double?)Json.Kpi(missing, "teu_plan")["value"]);
        Assert.Null((double?)Json.Kpi(missing, "teu_plan_pct")["value"]);
    }

    /// <summary>
    /// #7: cột mới có giá trị sau đồng bộ; dấu chép lại của migration làm lần kế tiếp chép lại lịch sử QUAYJOB, GATE_MONITOR, CNTR_DETAILS
    /// một lần (RORO_QUAYJOB không); BLOCK chép đủ.
    /// </summary>
    [Fact]
    public async Task Recopy_marks_refill_history_once_and_block_is_copied()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 2).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        tos.Gates.Add(new FakeGateMove { RowGuid = Guid.NewGuid(), TimeIn = new DateTime(2026, 11, 10, 8, 0, 0), TimeOut = new DateTime(2026, 11, 10, 9, 0, 0) });
        tos.Dwell.Add(new FakeYardStay { Id = 500, DateIn = new DateTime(2026, 11, 1), DateOut = new DateTime(2026, 11, 10) });
        var group = new TosRoroGroup(new DateOnly(2026, 11, 10), "SHIPA2026", "HYU", "DS", "1", 1, 0, 0);
        tos.Roro.Add(group);
        tos.Blocks.AddRange([new FakeBlock { Name = "A1", Capacity = 10, IsVirtual = false }, new FakeBlock { Name = "VV", IsVirtual = true }]);

        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Equal(2, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.BLOCK"));
        Assert.Equal(1, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.BLOCK WHERE IS_VIRTUAL = 1 AND CAPACITY IS NULL"));

        // TOS có giá trị cột mới cho dòng đã chép (update_time cũ): như bản chép cũ trước migration, dòng ngoài khoảng giữ trống.
        foreach (var job in tos.QuayJobs) job.DMethod = "TAU-BAI";
        tos.Gates[0].TruckNo = "15C-999.99";
        tos.Dwell[0].OprId = "MSC";
        tos.RoroInfo[group] = new FakeRoroCargoInfo("Kia", new DateTime(2026, 11, 9), null);
        await SyncAsync(admin, "2026-11-25", "2026-11-30");
        Assert.Equal(0, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.QUAYJOB WHERE DMethod_CD IS NOT NULL"));
        // RORO_CARGO_DETAILS là danh mục: so cả bảng nên tự nhận cột mới.
        Assert.Equal("Kia", await ScalarAsync<string>(factory, "SELECT Manufacturer FROM tos.RORO_CARGO_DETAILS"));

        await ExecuteAsync(factory, OpsDhktV119.RecopyMarksSql);
        await ExecuteAsync(factory, OpsDhktV119.RecopyMarksSql); // chạy lại không trùng
        Assert.Equal(3, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.SyncWatermark WHERE TableName LIKE N'@recopy:%'"));

        tos.Reads.Clear();
        await SyncAsync(admin, "2026-11-25", "2026-11-30");
        Assert.Equal(2, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.QUAYJOB WHERE DMethod_CD = N'TAU-BAI'"));
        Assert.Equal("15C-999.99", await ScalarAsync<string>(factory, "SELECT TruckNo FROM tos.GATE_MONITOR"));
        Assert.Equal("MSC", await ScalarAsync<string>(factory, "SELECT OprID FROM tos.CNTR_DETAILS"));
        foreach (var table in TosRawTables.RecopiedV119)
            Assert.Contains(tos.Reads, r => r.Table == table && r.From == TosRules.FirstSyncFrom.ToDateTime(TimeOnly.MinValue));
        Assert.DoesNotContain(tos.Reads, r => r.Table == TosRawTables.RoroQuayJob && r.From == TosRules.FirstSyncFrom.ToDateTime(TimeOnly.MinValue));
        // Dấu bị xoá khi lần chép thành công: lần sau đọc khoảng thường.
        Assert.Equal(0, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.SyncWatermark WHERE TableName LIKE N'@recopy:%'"));
        tos.Reads.Clear();
        await SyncAsync(admin, "2026-11-25", "2026-11-30");
        Assert.DoesNotContain(tos.Reads, r => r.From == TosRules.FirstSyncFrom.ToDateTime(TimeOnly.MinValue));
    }

    /// <summary>v1.19 mục 20.1 "Dòng đang mở": cont chưa ra bãi chép như ảnh chụp; ra bãi rồi thì rời ảnh mở, về theo DateOut; không trùng.</summary>
    [Fact]
    public async Task Open_yard_rows_are_snapshotted_and_move_to_date_out_when_closed()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Dwell.Add(new FakeYardStay { Id = 701, DateIn = new DateTime(2025, 1, 5), DateOut = null, OprId = "MSC" }); // vào trước mọi khoảng
        tos.Dwell.Add(new FakeYardStay { Id = 702, DateIn = new DateTime(2026, 11, 5), DateOut = null, OprId = "ONE" });
        tos.Dwell.Add(new FakeYardStay { Id = 703, DateIn = new DateTime(2026, 11, 1), DateOut = new DateTime(2026, 11, 3) });
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Equal(2, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.CNTR_DETAILS WHERE DateOut IS NULL"));
        Assert.Equal(3, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.CNTR_DETAILS"));
        Assert.Contains(tos.Reads, r => r.Table == TosRawTables.CntrDetails && r.Open && r.Take == TosRawCopy.PageSize);

        // 701 ra bãi 10/12 (sau khoảng lần này), 702 bị xoá khỏi TOS, thêm 704 mới vào bãi.
        tos.Dwell.Single(c => c.Id == 701).DateOut = new DateTime(2026, 12, 10);
        tos.Dwell.RemoveAll(c => c.Id == 702);
        tos.Dwell.Add(new FakeYardStay { Id = 704, DateIn = new DateTime(2026, 11, 20), DateOut = null });
        await SyncAsync(admin, "2026-11-25", "2026-11-30");
        Assert.Equal(704m, await ScalarAsync<decimal>(factory, "SELECT ID FROM tos.CNTR_DETAILS WHERE DateOut IS NULL"));
        Assert.Equal(0, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.CNTR_DETAILS WHERE ID = 701")); // chưa tới ngày DateOut

        await SyncAsync(admin, "2026-12-01", "2026-12-15");
        Assert.Equal(1, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.CNTR_DETAILS WHERE ID = 701 AND DateOut = '2026-12-10'"));
        Assert.Equal(1, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.CNTR_DETAILS WHERE DateOut IS NULL"));
        Assert.Equal(0, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM (SELECT ID FROM tos.CNTR_DETAILS GROUP BY ID HAVING COUNT(*) > 1) AS d"));
    }

    private static async Task SyncAsync(ApiSession admin, string from, string to)
    {
        using var response = await admin.PostAsync("/api/sync/tos", new { from, to });
        await Expect.Status(response, HttpStatusCode.OK);
    }

    private static async Task ExecuteAsync(DvpApiFactory factory, string sql)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString(factory.DatabaseName));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql; // hằng trong code
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<T> ScalarAsync<T>(DvpApiFactory factory, string sql)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString(factory.DatabaseName));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql; // hằng trong test
        return (T)(await command.ExecuteScalarAsync())!;
    }
}

/// <summary>#1: migration Auth v1.19 cấp mã opc/opr/data.targets theo luật 20.2, chạy lại không trùng, đổi stamp đúng vai trò.</summary>
public sealed class OpsPermissionMigrationTests : IAsyncLifetime
{
    private const string Before = "20261218031307_AdminExtrasV116";
    private const string Target = "20261221020205_OpsPermissionsV119";

    private readonly string _database = TestDatabase.NewName();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private AuthDbContext Auth() => new(new DbContextOptionsBuilder<AuthDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", AuthDbContext.Schema))
        .Options);

    private async Task MigrateAsync(string target)
    {
        await using var db = Auth();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task InsertRoleAsync(string id, bool system, params string[] codes)
    {
        await using var db = Auth();
        var name = $"Vai trò {id}";
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO auth.AspNetRoles (Id, Name, NormalizedName, Description, IsSystem, ConcurrencyStamp)
            VALUES ({id}, {name}, {name.ToUpperInvariant()}, {""}, {system}, {"stamp-" + id})
            """);
        foreach (var code in codes)
            await db.Database.ExecuteSqlAsync($"INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue) VALUES ({id}, {"perm"}, {code})");
    }

    private async Task<Dictionary<string, List<string>>> ClaimsAsync()
    {
        await using var db = Auth();
        var rows = await db.RoleClaims.AsNoTracking().Where(c => c.ClaimType == "perm").Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync();
        return rows.GroupBy(r => r.RoleId).ToDictionary(g => g.Key, g => g.Select(r => r.ClaimValue!).Order(StringComparer.Ordinal).ToList());
    }

    private async Task<Dictionary<string, string?>> StampsAsync()
    {
        await using var db = Auth();
        return await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.ConcurrencyStamp);
    }

    [Fact]
    public async Task Roles_get_opc_opr_and_targets_codes_once()
    {
        await MigrateAsync(Before);
        await InsertRoleAsync("tp", false, "container.tp_summary.view", "container.tp_monthly.view");
        await InsertRoleAsync("rr", false, "roro.rr_summary.view");
        await InsertRoleAsync("both", false, "container.tp_summary.view", "roro.rr_summary.view");
        await InsertRoleAsync("op", false, "container.op_summary.view");                 // không có tp_summary: không nhận
        await InsertRoleAsync("tp-upper", false, "CONTAINER.TP_SUMMARY.VIEW");          // khác hoa thường: không phải mã đó (BIN2)
        await InsertRoleAsync("sys", true, "admin:roles", "data.sync");
        await InsertRoleAsync("partial", false, "container.tp_summary.view", "opc.pd_plan.view"); // đã có 1 mã: không chèn trùng
        var before = await StampsAsync();

        await MigrateAsync(Target);
        var claims = await ClaimsAsync();
        var opc = Rbac.LeavesOf("opc.").Append(Rbac.OpcScopePlate).ToArray();
        var opr = Rbac.LeavesOf("opr.");
        Assert.Equal(23, opc.Length);
        Assert.Equal(14, opr.Length);

        Assert.Equal(Sorted(["container.tp_summary.view", "container.tp_monthly.view", .. opc]), claims["tp"]);
        Assert.Equal(Sorted(["roro.rr_summary.view", .. opr]), claims["rr"]);
        Assert.Equal(Sorted(["container.tp_summary.view", "roro.rr_summary.view", .. opc, .. opr]), claims["both"]);
        Assert.Equal(["container.op_summary.view"], claims["op"]);
        Assert.Equal(["CONTAINER.TP_SUMMARY.VIEW"], claims["tp-upper"]);
        Assert.Equal(Sorted(["admin:roles", "data.sync", Permissions.DataTargets]), claims["sys"]);
        Assert.Equal(Sorted(["container.tp_summary.view", .. opc]), claims["partial"]);

        var after = await StampsAsync();
        foreach (var changed in new[] { "tp", "rr", "both", "sys", "partial" }) Assert.NotEqual(before[changed], after[changed]);
        foreach (var same in new[] { "op", "tp-upper" }) Assert.Equal(before[same], after[same]);

        // Chạy lại Up (xoá dòng lịch sử rồi migrate): không trùng, không đổi stamp.
        await using (var db = Auth())
            await db.Database.ExecuteSqlAsync($"DELETE FROM auth.__EFMigrationsHistory WHERE MigrationId = {Target}");
        await MigrateAsync(Target);
        Assert.Equal(claims, await ClaimsAsync());
        Assert.Equal(after, await StampsAsync());

        // Down xoá đúng các mã mới.
        await MigrateAsync(Before);
        var down = await ClaimsAsync();
        Assert.Equal(["container.tp_monthly.view", "container.tp_summary.view"], down["tp"]);
        Assert.Equal(["admin:roles", "data.sync"], down["sys"]);
        Assert.DoesNotContain(down.Values.SelectMany(c => c), c => c.StartsWith("opc.", StringComparison.Ordinal) || c.StartsWith("opr.", StringComparison.Ordinal));
    }

    private static List<string> Sorted(IEnumerable<string> codes) => codes.Order(StringComparer.Ordinal).ToList();
}
