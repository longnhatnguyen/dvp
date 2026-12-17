using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Mock;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Tests;

/// <summary>DB số liệu cảng seed từ bộ sinh mock phải chứa đúng từng dòng, đúng thứ tự của bản mock.</summary>
public sealed class PortDatabaseTests : IAsyncLifetime
{
    private readonly string _directory = TestPaths.NewDirectory();
    private readonly MockPortDataSource _mock = new();

    private PortDbContext NewContext() => new(new DbContextOptionsBuilder<PortDbContext>()
        .UseSqlite($"Data Source={Path.Combine(_directory, "port.db")};Pooling=False").Options);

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
}
