using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DvpDashboard.Tests;

/// <summary>
/// Migration v1.16 (test bắt buộc 18.7 #3 "8 mã cũ giữ nguyên", #6 "vai trò hệ thống có đủ 3 mã"). Dựng DB ở migration ngay trước,
/// chèn dữ liệu kiểu cũ, rồi chạy migration thật qua EF trên DB SQL Server riêng.
/// </summary>
public sealed class AdminExtrasMigrationTests : IAsyncLifetime
{
    private const string AuthBefore = "20261218013553_AddSavedFiltersAndFavorites";
    private const string AuthTarget = "20261218031307_AdminExtrasV116";
    private const string PortBefore = "20261218012808_AddTosRawCopy";
    private const string PortTarget = "20261218031310_DepartmentActiveSortOrder";
    private static readonly string[] NewCodes = [Permissions.AdminSettings, Permissions.AdminOrg, Permissions.AdminGroups];

    private readonly string _database = TestDatabase.NewName();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private AuthDbContext Auth() => new(new DbContextOptionsBuilder<AuthDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", AuthDbContext.Schema))
        .Options);

    private PortDbContext Port() => new(new DbContextOptionsBuilder<PortDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", PortDbContext.Schema))
        .Options);

    private async Task MigrateAuthAsync(string target)
    {
        await using var db = Auth();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task MigratePortAsync(string target)
    {
        await using var db = Port();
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
    public async Task Auth_migration_gives_system_roles_the_three_new_codes_once()
    {
        await MigrateAuthAsync(AuthBefore);
        string[] oldAdmin = ["admin:audit", "admin:roles", "admin:users", "data.sync"];
        await InsertRoleAsync("sys", true, oldAdmin);
        await InsertRoleAsync("sys-org", true, [.. oldAdmin, "admin:org"]);       // đã có 1 mã: không chèn trùng
        await InsertRoleAsync("sys-full", true, [.. oldAdmin, .. NewCodes]);      // đã đủ: không đổi stamp
        await InsertRoleAsync("sys-case", true, [.. oldAdmin, "ADMIN:ORG"]);      // mã khác hoa thường không phải mã thật
        await InsertRoleAsync("thuong", false, "admin:users", "container.tp_mix.view"); // vai trò thường có admin:*: không được tự thêm

        await MigrateAuthAsync(AuthTarget);
        var claims = await ClaimsAsync();
        var stamps = await StampsAsync();

        string[] expected = [.. oldAdmin, .. NewCodes];
        foreach (var id in new[] { "sys", "sys-org", "sys-full" })
            Assert.Equal(expected.Order(StringComparer.Ordinal), claims[id]);
        Assert.Equal(expected.Append("ADMIN:ORG").Order(StringComparer.Ordinal), claims["sys-case"]);
        Assert.Equal(["admin:users", "container.tp_mix.view"], claims["thuong"]);

        Assert.NotEqual("stamp-sys", stamps["sys"]);
        Assert.NotEqual("stamp-sys-org", stamps["sys-org"]);
        Assert.NotEqual("stamp-sys-case", stamps["sys-case"]);
        Assert.Equal("stamp-sys-full", stamps["sys-full"]);
        Assert.Equal("stamp-thuong", stamps["thuong"]);

        // Down chỉ thu hẹp: bỏ 3 mã mới, giữ mã cũ; Up lại ra đúng tập.
        await MigrateAuthAsync(AuthBefore);
        var down = await ClaimsAsync();
        Assert.Equal(oldAdmin.Order(StringComparer.Ordinal), down["sys"]);
        Assert.Equal(oldAdmin.Order(StringComparer.Ordinal), down["sys-full"]);
        Assert.Equal(["admin:users", "container.tp_mix.view"], down["thuong"]);
        await MigrateAuthAsync(AuthTarget);
        Assert.Equal(expected.Order(StringComparer.Ordinal), (await ClaimsAsync())["sys"]);
    }

    [Fact]
    public async Task Port_migration_keeps_the_eight_legacy_departments()
    {
        await MigratePortAsync(PortBefore);
        // 8 mã cũ như DB trước v1.16 (Id theo thứ tự seed); một tên đã sửa tay để chứng minh migration không ghi đè tên.
        var legacy = DepartmentCatalog.Seed.Select((d, i) => (Id: (long)(i + 1), d.Code, Name: d.Code == "KTB" ? "Khai thác bãi (đã sửa)" : d.Name))
            .ToList();
        await using (var db = Port())
            foreach (var (id, code, name) in legacy)
                await db.Database.ExecuteSqlAsync($"INSERT INTO port.Departments (Id, Code, Name) VALUES ({id}, {code}, {name})");

        await MigratePortAsync(PortTarget);
        await using (var db = Port())
        {
            var rows = await db.Departments.AsNoTracking().OrderBy(d => d.SortOrder).ToListAsync();
            Assert.Equal(legacy.Select(l => (l.Code, l.Name)), rows.Select(r => (r.Code, r.Name)));
            Assert.All(rows, r => Assert.True(r.Active));
            Assert.Equal(Enumerable.Range(1, 8), rows.Select(r => r.SortOrder));

            // Seed lúc khởi động sau migration: không sửa tên, không bật lại phòng đã ngừng dùng; chỉ thêm mã thiếu, xếp cuối.
            await db.Database.ExecuteSqlAsync($"UPDATE port.Departments SET Active = 0 WHERE Code = {"ANC"}");
            await db.Database.ExecuteSqlAsync($"DELETE FROM port.Departments WHERE Code = {"CG"}");
        }
        await using (var db = Port())
            await DepartmentCatalog.SeedAsync(db);
        await using (var db = Port())
        {
            var rows = await db.Departments.AsNoTracking().OrderBy(d => d.SortOrder).ToListAsync();
            Assert.Equal(8, rows.Count);
            Assert.Equal("Khai thác bãi (đã sửa)", rows.Single(r => r.Code == "KTB").Name);
            Assert.False(rows.Single(r => r.Code == "ANC").Active);
            Assert.Equal("CG", rows[^1].Code);
            Assert.True(rows[^1].Active);
            Assert.Equal(9, rows[^1].SortOrder);
        }
    }

    /// <summary>
    /// VAN_DIJK M3: lỗi trùng khi lưu nhóm/phòng ban/chức vụ chỉ thành 409 khi là SQL 2601/2627 và message nêu đúng tên chỉ mục/khoá
    /// (DbErrors.IsUniqueViolation). Test này giữ tên đó khớp với DB thật: đổi tên chỉ mục mà quên sửa code thì đỏ ở đây.
    /// </summary>
    [Fact]
    public async Task Unique_violations_name_the_index_the_409_mapping_relies_on()
    {
        await MigrateAuthAsync(AuthTarget);
        await MigratePortAsync(PortTarget);

        await using (var db = Auth())
        {
            await db.Database.ExecuteSqlAsync($"INSERT INTO auth.Groups (Id, Name, NameNormalized, Description, ConcurrencyStamp) VALUES ({"g1"}, {"A"}, {"A"}, {""}, {"s"})");
            var group = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
                $"INSERT INTO auth.Groups (Id, Name, NameNormalized, Description, ConcurrencyStamp) VALUES ({"g2"}, {"a"}, {"A"}, {""}, {"s"})"));
            Assert.Equal(2601, group.Number);
            Assert.Contains("IX_Groups_NameNormalized", group.Message, StringComparison.Ordinal);

            await db.Database.ExecuteSqlAsync($"INSERT INTO auth.Positions (Code, Name, Active, SortOrder) VALUES ({"KTV"}, {"Kỹ thuật viên"}, {true}, {1})");
            var position = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
                $"INSERT INTO auth.Positions (Code, Name, Active, SortOrder) VALUES ({"ktv"}, {"Khác"}, {true}, {2})"));
            Assert.Equal(2627, position.Number);
            Assert.Contains("PK_Positions", position.Message, StringComparison.Ordinal);
        }
        await using (var db = Port())
        {
            await db.Database.ExecuteSqlAsync($"INSERT INTO port.Departments (Id, Code, Name, Active, SortOrder) VALUES ({1L}, {"IT"}, {"CNTT"}, {true}, {1})");
            var department = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
                $"INSERT INTO port.Departments (Id, Code, Name, Active, SortOrder) VALUES ({2L}, {"it"}, {"Khác"}, {true}, {2})"));
            Assert.Equal(2601, department.Number);
            Assert.Contains("IX_Departments_Code", department.Message, StringComparison.Ordinal);
        }
    }
}
