using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// DB số liệu cảng (contract v1.6): không còn số mock, chỉ còn danh mục phòng ban seed cố định. Mọi số có sau lần đồng bộ TOS đầu tiên.
/// </summary>
public sealed class PortDatabaseTests : IAsyncLifetime
{
    private readonly string _database = TestDatabase.NewName();

    private DbContextOptions<PortDbContext> Options => new DbContextOptionsBuilder<PortDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database)).Options;

    private PortDbContext NewContext() => new(Options);

    private async Task<DepartmentCatalog> NewCatalogAsync()
    {
        var catalog = new DepartmentCatalog(new PooledDbContextFactory<PortDbContext>(Options));
        await catalog.LoadAsync();
        return catalog;
    }

    public async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();
        await DepartmentCatalog.SeedAsync(db);
    }

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    [Fact]
    public async Task Fresh_database_has_the_department_catalog_in_seed_order_and_no_numbers()
    {
        var catalog = await NewCatalogAsync();
        Assert.Equal(DepartmentCatalog.Seed.Select(d => (d.Code, d.Name)), catalog.Departments.Select(d => (d.Code, d.Name)));
        // v1.16 mục 18.3: seed đang dùng, thứ tự hiển thị theo thứ tự seed.
        Assert.All(catalog.Departments, d => Assert.True(d.Active));
        Assert.Equal(Enumerable.Range(1, DepartmentCatalog.Seed.Count), catalog.Departments.Select(d => d.SortOrder));

        await using var db = NewContext();
        Assert.Equal(0, await db.SyncRuns.CountAsync());
        Assert.Equal(0, await db.ContainerDaily.CountAsync());
        Assert.Equal(0, await db.RevenueDaily.CountAsync());
        Assert.Equal(0, await db.StaffMonthly.CountAsync());
    }

    [Fact]
    public async Task Seeding_twice_adds_nothing()
    {
        await using (var db = NewContext())
            await DepartmentCatalog.SeedAsync(db);

        await using var check = NewContext();
        Assert.Equal(DepartmentCatalog.Seed.Count, await check.Departments.CountAsync());
    }

    /// <summary>DB cũ thiếu mã thì thêm, mã đã có giữ nguyên tên (admin có thể đã dựa vào tên đó).</summary>
    [Fact]
    public async Task Seeding_adds_missing_codes_and_keeps_existing_names()
    {
        await using (var db = NewContext())
        {
            await db.Departments.Where(d => d.Code == "HCNS").ExecuteDeleteAsync();
            await db.Database.ExecuteSqlAsync($"UPDATE port.Departments SET Name = {"Tên đã sửa"} WHERE Code = {"KTVT"}");
            await DepartmentCatalog.SeedAsync(db);
        }

        var catalog = await NewCatalogAsync();
        Assert.Equal(DepartmentCatalog.Seed.Count, catalog.Departments.Count);
        Assert.Equal("Tên đã sửa", catalog.NameOf("KTVT"));
        Assert.Equal("Hành chính – Nhân sự", catalog.NameOf("HCNS"));
        Assert.Equal("HCNS", catalog.Departments[^1].Code); // thêm sau cùng, không chen vào giữa
    }

    [Fact]
    public async Task Unknown_code_shows_the_code_itself()
    {
        var catalog = await NewCatalogAsync();
        Assert.Equal("XYZ", catalog.NameOf("XYZ"));
    }
}
