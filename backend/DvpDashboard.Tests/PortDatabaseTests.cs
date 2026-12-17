using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Mock;
using DvpDashboard.Api.Kpi;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>DB số liệu cảng seed từ bộ sinh mock phải chứa đúng từng dòng, đúng thứ tự của bản mock.</summary>
public sealed class PortDatabaseTests : IAsyncLifetime
{
    private readonly string _directory = TestPaths.NewDirectory();
    private readonly MockPortDataSource _mock = new();

    private DbContextOptions<PortDbContext> Options => new DbContextOptionsBuilder<PortDbContext>()
        .UseSqlite($"Data Source={Path.Combine(_directory, "port.db")};Pooling=False").Options;

    private PortDbContext NewContext() => new(Options);

    private async Task<EfPortDataSource> NewSourceAsync()
    {
        var source = new EfPortDataSource(new PooledDbContextFactory<PortDbContext>(Options));
        await source.LoadCatalogAsync();
        return source;
    }

    private static readonly DateRange AllYears = new(new DateOnly(2024, 1, 1), new DateOnly(2026, 12, 31));

    public async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();
        await PortDatabase.SeedAsync(db);
    }

    public Task DisposeAsync()
    {
        TestPaths.TryDelete(_directory);
        return Task.CompletedTask;
    }

    private static Task<List<T>> InOrder<T>(DbSet<T> set) where T : class =>
        set.AsNoTracking().OrderBy(x => EF.Property<long>(x, PortDbContext.IdColumn)).ToListAsync();

    [Fact]
    public async Task Seeded_rows_equal_mock_rows_in_order()
    {
        await using var db = NewContext();

        Assert.Equal(_mock.Departments, await InOrder(db.Departments));
        Assert.Equal(MockPortDataSource.BerthNames, (await InOrder(db.Berths)).Select(b => b.Name));
        Assert.Equal(_mock.VesselCalls, await InOrder(db.VesselCalls));
        Assert.Equal(_mock.CraneShifts, await InOrder(db.CraneShifts));
        Assert.Equal(_mock.YardDays, await InOrder(db.YardDays));
        Assert.Equal(_mock.GateDays, await InOrder(db.GateDays));
        Assert.Equal(_mock.Equipment, await InOrder(db.Equipment));
        Assert.Equal(_mock.Workforce, await InOrder(db.Workforce));
        Assert.Equal(_mock.Plans, await InOrder(db.Plans));

        var lines = await db.FinanceLines.AsNoTracking().OrderBy(f => f.Id).ToListAsync();
        var expected = _mock.Finance.SelectMany(f =>
            f.Revenue.Select(kv => (f.Month, FinanceLine.Revenue, kv.Key, kv.Value))
                .Concat(f.Cost.Select(kv => (f.Month, FinanceLine.Cost, kv.Key, kv.Value))));
        Assert.Equal(expected, lines.Select(l => (l.Month, l.Kind, l.Item, l.Amount)));
    }

    [Fact]
    public async Task Seeding_twice_adds_nothing()
    {
        await using (var db = NewContext())
            await PortDatabase.SeedAsync(db);

        await using var check = NewContext();
        Assert.Equal(_mock.VesselCalls.Count, await check.VesselCalls.CountAsync());
        Assert.Equal(_mock.Departments.Count, await check.Departments.CountAsync());
    }

    [Fact]
    public async Task Catalog_matches_mock()
    {
        var source = await NewSourceAsync();
        Assert.Equal(_mock.DataStart, source.DataStart);
        Assert.Equal(_mock.DataEnd, source.DataEnd);
        Assert.Equal(_mock.BerthCount, source.BerthCount);
        Assert.Equal(_mock.Departments, source.Departments);
    }

    [Fact]
    public async Task Range_queries_equal_mock_for_a_quarter()
    {
        var source = await NewSourceAsync();
        var q3 = new DateRange(new DateOnly(2025, 7, 1), new DateOnly(2025, 9, 30));
        var all = AccessScope.Of([Permissions.WorkforceAll], null);

        Assert.Equal(await _mock.GetVesselCallsAsync(q3), await source.GetVesselCallsAsync(q3));
        Assert.Equal(await _mock.GetCraneShiftsAsync(q3), await source.GetCraneShiftsAsync(q3));
        Assert.Equal(await _mock.GetYardDaysAsync(q3), await source.GetYardDaysAsync(q3));
        Assert.Equal(await _mock.GetGateDaysAsync(q3), await source.GetGateDaysAsync(q3));
        Assert.Equal(await _mock.GetEquipmentAsync(q3), await source.GetEquipmentAsync(q3));
        Assert.Equal(await _mock.GetWorkforceAsync(q3, all), await source.GetWorkforceAsync(q3, all));
        Assert.Equal(await _mock.GetPlansAsync(q3), await source.GetPlansAsync(q3));

        var expectedFinance = await _mock.GetFinanceAsync(q3);
        var finance = await source.GetFinanceAsync(q3);
        Assert.Equal(expectedFinance.Select(f => f.Month), finance.Select(f => f.Month));
        Assert.Equal(expectedFinance.Select(f => f.Revenue.ToList()), finance.Select(f => f.Revenue.ToList()));
        Assert.Equal(expectedFinance.Select(f => f.Cost.ToList()), finance.Select(f => f.Cost.ToList()));
        Assert.Equal(expectedFinance.Select(f => f.TotalRevenue - f.TotalCost), finance.Select(f => f.TotalRevenue - f.TotalCost));
    }

    /// <summary>Người chỉ xem phòng mình: câu SQL có điều kiện phòng, và DB không trả ra dòng nào của phòng khác.</summary>
    [Fact]
    public async Task Own_scope_workforce_query_filters_department_in_sql()
    {
        var source = await NewSourceAsync();
        var own = AccessScope.Of([Permissions.WorkforceOwn], "KTVT");

        var rows = await source.GetWorkforceAsync(AllYears, own);
        Assert.Equal(35, rows.Count); // 35 tháng thực hiện (01/2024–11/2026), mỗi tháng 1 dòng của KTVT
        Assert.All(rows, r => Assert.Equal("KTVT", r.DepartmentCode));

        await using var db = NewContext();
        var sql = EfPortDataSource.WorkforceQuery(db, AllYears, own).ToQueryString();
        Assert.Contains("\"DepartmentCode\" = @", sql);
        Assert.Contains("'KTVT'", sql); // ToQueryString in giá trị tham số ở đầu câu (.param set)
        // Đối chứng: phạm vi toàn cảng không có điều kiện phòng.
        var allSql = EfPortDataSource.WorkforceQuery(db, AllYears, AccessScope.Of([Permissions.WorkforceAll], null)).ToQueryString();
        Assert.DoesNotContain("\"DepartmentCode\" = @", allSql);
    }

    [Fact]
    public async Task No_workforce_permission_reads_nothing()
    {
        var source = await NewSourceAsync();
        Assert.Empty(await source.GetWorkforceAsync(AllYears, AccessScope.Of([Permissions.Finance], "KTVT")));
    }
}
