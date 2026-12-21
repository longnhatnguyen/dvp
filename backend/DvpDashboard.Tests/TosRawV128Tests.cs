using System.Net;
using DvpDashboard.Api.Migrations.Port;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DvpDashboard.Tests;

/// <summary>Contract v1.28 mục 20.1b: chép thô thêm cột và 5 bảng danh mục TOS; dấu chép lại cho QUAYJOB, CNTR_DETAILS.</summary>
public sealed class TosRawV128Tests
{
    private static readonly DateTime From = TosRules.FirstSyncFrom.ToDateTime(TimeOnly.MinValue);

    /// <summary>
    /// Cột mới và 5 danh mục mới về bản chép; RORO_MNF_LD có ShipKey nhưng không làm chuyến phải tính lại; dấu của migration làm lần
    /// kế tiếp chép lại lịch sử QUAYJOB, CNTR_DETAILS một lần (GATE_MONITOR, RORO_QUAYJOB không).
    /// </summary>
    [Fact]
    public async Task New_columns_and_catalogs_are_copied_and_recopy_marks_refill_history()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 2).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        tos.Gates.Add(new FakeGateMove { RowGuid = Guid.NewGuid(), TimeIn = new DateTime(2026, 11, 10, 8, 0, 0), TimeOut = new DateTime(2026, 11, 10, 9, 0, 0) });
        tos.Dwell.Add(new FakeYardStay { Id = 500, DateIn = new DateTime(2026, 11, 1), DateOut = new DateTime(2026, 11, 10) });
        tos.Dwell.Add(new FakeYardStay { Id = 501, DateIn = new DateTime(2026, 11, 2), DateOut = null, CmStatus = "S", LocalSzpt = "22G1", CjMode = "HBAI" });
        var group = new TosRoroGroup(new DateOnly(2026, 11, 10), "SHIPA2026", "HYU", "DS", "1", 1, 0, 0);
        tos.Roro.Add(group);
        tos.RoroInfo[group] = new FakeRoroCargoInfo("Kia", null, null, "S", "B1");
        var old = FakeTosSource.OldUpdateTime;
        tos.RawCatalogs[TosRawTables.Vessels] = [[Guid.NewGuid(), "SHIPA", "Tàu A", "RO", true, old]];
        tos.RawCatalogs[TosRawTables.RoroBlock] = [[Guid.NewGuid(), "B1", 30, 8, old], [Guid.NewGuid(), "CT", null, null, old]];
        tos.RawCatalogs[TosRawTables.RoroMnfLd] = [[Guid.NewGuid(), "SHIPB2026", "1", "Kia", "VIN0001", old]];
        tos.RawCatalogs[TosRawTables.CargoType] = [[Guid.NewGuid(), "RF", "Reefer", old]];
        tos.RawCatalogs[TosRawTables.Equipments] = [[Guid.NewGuid(), "RTG01", "RS", "RTG 1", old]];

        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Equal(1, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.VESSELS WHERE ShipName = N'Tàu A' AND IsROROVessel = 1"));
        Assert.Equal(2, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.RORO_BLOCK"));
        Assert.Equal("VIN0001", await ScalarAsync<string>(factory, "SELECT VINNo FROM tos.RORO_MNF_LD"));
        Assert.Equal("Reefer", await ScalarAsync<string>(factory, "SELECT Description FROM tos.CARGO_TYPE"));
        Assert.Equal("RTG 1", await ScalarAsync<string>(factory, "SELECT MKR_NAME FROM tos.EQUIPMENTS"));
        Assert.Equal("S", await ScalarAsync<string>(factory, "SELECT CMStatus FROM tos.CNTR_DETAILS WHERE ID = 501"));
        Assert.Equal("22G1", await ScalarAsync<string>(factory, "SELECT LocalSZPT FROM tos.CNTR_DETAILS WHERE ID = 501"));
        Assert.Equal("B1", await ScalarAsync<string>(factory, "SELECT cBlock FROM tos.RORO_CARGO_DETAILS WHERE CMStatus = N'S'"));

        // TOS có giá trị cột mới cho dòng đã chép, update_time cũ: dòng ngoài khoảng giữ trống như bản chép trước migration.
        foreach (var job in tos.QuayJobs) (job.CntrNo, job.CargoType, job.CMaLoaiPt1, job.DMethodOut) = ("MSCU1234567", "GP", "PT1", "TAU");
        tos.Dwell.Single(c => c.Id == 500).CmStatus = "D";
        tos.RawCatalogs[TosRawTables.Equipments][0][3] = "RTG 1 mới";
        await SyncAsync(admin, "2026-11-25", "2026-11-30");
        Assert.Equal(0, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.QUAYJOB WHERE CntrNo IS NOT NULL"));
        Assert.Equal("RTG 1 mới", await ScalarAsync<string>(factory, "SELECT MKR_NAME FROM tos.EQUIPMENTS")); // danh mục: so cả dòng

        await ExecuteAsync(factory, TosRawMoreV128.RecopyMarksSql);
        await ExecuteAsync(factory, TosRawMoreV128.RecopyMarksSql); // chạy lại không trùng
        Assert.Equal(2, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.SyncWatermark WHERE TableName LIKE N'@recopy:%'"));

        tos.Reads.Clear();
        await SyncAsync(admin, "2026-11-25", "2026-11-30");
        Assert.Equal(2, await ScalarAsync<int>(factory,
            "SELECT COUNT(*) FROM tos.QUAYJOB WHERE CntrNo = N'MSCU1234567' AND CARGO_TYPE = N'GP' AND cMaLoaiPT1 = N'PT1' AND DMethod_OUT_CD = N'TAU'"));
        Assert.Equal("D", await ScalarAsync<string>(factory, "SELECT CMStatus FROM tos.CNTR_DETAILS WHERE ID = 500"));
        foreach (var table in TosRawTables.RecopiedV128)
            Assert.Contains(tos.Reads, r => r.Table == table && r.From == From);
        Assert.DoesNotContain(tos.Reads, r => (r.Table == TosRawTables.GateMonitor || r.Table == TosRawTables.RoroQuayJob) && r.From == From);
        Assert.Equal(0, await ScalarAsync<int>(factory, "SELECT COUNT(*) FROM tos.SyncWatermark WHERE TableName LIKE N'@recopy:%'"));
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

/// <summary>Migration Port v1.28 <c>TosRawMoreV128</c>: dấu chép lại chỉ khi đã có bản chép, chạy lại không trùng; Down bỏ bảng, cột, dấu.</summary>
public sealed class TosRawMoreMigrationTests : IAsyncLifetime
{
    private const string Before = "20261221031236_QuayJobCoveringIndexV119";
    private const string Target = "20261221100601_TosRawMoreV128";

    private readonly string _database = TestDatabase.NewName();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private PortDbContext Port() => new(new DbContextOptionsBuilder<PortDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", PortDbContext.Schema))
        .Options);

    private async Task MigrateAsync(string target)
    {
        await using var db = Port();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task<int> CountAsync(FormattableString sql)
    {
        await using var db = Port();
        return await db.Database.SqlQuery<int>(sql).SingleAsync();
    }

    private Task<int> MarksAsync() => CountAsync($"SELECT COUNT(*) AS Value FROM tos.SyncWatermark WHERE TableName LIKE N'@recopy:%'");

    private Task<int> NewTablesAsync() => CountAsync($"""
        SELECT COUNT(*) AS Value FROM sys.tables
        WHERE SCHEMA_NAME(schema_id) = N'tos' AND name IN (N'VESSELS', N'RORO_BLOCK', N'RORO_MNF_LD', N'CARGO_TYPE', N'EQUIPMENTS')
        """);

    private Task<int> NewColumnsAsync() => CountAsync($"""
        SELECT COUNT(*) AS Value FROM sys.columns
        WHERE (object_id = OBJECT_ID(N'tos.QUAYJOB') AND name IN (N'CntrNo', N'CARGO_TYPE', N'cMaLoaiPT1', N'DMethod_OUT_CD'))
           OR (object_id = OBJECT_ID(N'tos.CNTR_DETAILS') AND name IN (N'CMStatus', N'LocalSZPT', N'CJMode_CD'))
           OR (object_id = OBJECT_ID(N'tos.RORO_CARGO_DETAILS') AND name IN (N'CMStatus', N'cBlock'))
        """);

    [Fact]
    public async Task Up_marks_recopy_once_when_copied_and_down_reverts()
    {
        await MigrateAsync(Before);
        await using (var db = Port())
            await db.Database.ExecuteSqlAsync($"INSERT INTO tos.SyncWatermark (TableName, UpdateTime) VALUES (N'@copiedThrough', {new DateTime(2026, 12, 1)})");

        await MigrateAsync(Target);
        Assert.Equal(5, await NewTablesAsync());
        Assert.Equal(9, await NewColumnsAsync());
        Assert.Equal(2, await MarksAsync());
        await using (var db = Port())
            await db.Database.ExecuteSqlRawAsync(TosRawMoreV128.RecopyMarksSql); // chạy lại không trùng
        Assert.Equal(2, await MarksAsync());

        await MigrateAsync(Before);
        Assert.Equal(0, await NewTablesAsync());
        Assert.Equal(0, await NewColumnsAsync());
        Assert.Equal(0, await MarksAsync());
        await MigrateAsync(Target); // Up lại sau Down không lỗi
        Assert.Equal(5, await NewTablesAsync());
    }

    [Fact]
    public async Task No_marks_before_first_copy()
    {
        await MigrateAsync(Target);
        Assert.Equal(0, await MarksAsync());
    }
}
