using System.Net;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting;
using DvpDashboard.Api.Modules.Reporting.Public;
using DvpDashboard.Tests.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Migration <c>Rbac3Level</c> (contract v1.9 mục 4.4), test bắt buộc mục 16 #1, #2, #3. Chạy trên DB SQL Server riêng: dựng DB ở migration
/// ngay trước, chèn vai trò mang mã cũ, rồi chạy migration thật qua EF.
/// </summary>
public sealed class RbacMigrationTests(SyncedPortFixture fixture) : IClassFixture<SyncedPortFixture>, IAsyncLifetime
{
    private const string Before = "20261217045304_SeedDataSyncPermission";
    private const string Target = "20261217150000_Rbac3Level";

    private readonly string _database = TestDatabase.NewName();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    /// <summary>
    /// Test bắt buộc #1: mọi tập con của 6 mã số liệu cũ (64 vai trò, gồm mọi vai trò mẫu) × có/không phòng ban. Kỳ vọng tính bằng bản sao
    /// luật v1.8 (<see cref="LegacyAccessV18"/>) trên mã cũ; thực tế tính bằng code hiện tại trên mã sau migration, qua đúng handler màn số liệu.
    /// </summary>
    [Fact]
    public async Task Migration_keeps_every_old_permission_set_equivalent()
    {
        var roles = OldSubsets().Select((codes, i) => (Id: $"r{i:00}", Codes: codes)).ToList();
        await PrepareAsync(roles);
        await MigrateAsync(Target);
        var migrated = await ClaimsAsync();

        using var services = fixture.Factory.Services.CreateScope();
        var sender = services.ServiceProvider.GetRequiredService<ISender>();
        var everything = AccessScope.Of(PermissionCatalog.All.Where(c => c != Permissions.HrScopeOwn), null);
        var full = new Dictionary<string, DashboardDto>();
        foreach (var tab in Demo.DashboardTabs) full[tab] = await DashboardAsync(sender, tab, everything);

        var compared = 0;
        foreach (var (id, codes) in roles)
        {
            foreach (var department in new[] { null, "KTVT" })
            {
                var legacy = new LegacyAccessV18(codes, department);
                var current = AccessScope.Of(migrated.GetValueOrDefault(id) ?? [], department);
                var label = $"[{string.Join(", ", codes)}] phòng {department ?? "—"}";

                Assert.True(legacy.Tabs.SequenceEqual(current.Tabs), $"tabs lệch: {label}");
                Assert.True(legacy.WorkforceScope == current.WorkforceScopeName, $"workforceScope lệch: {label}");
                Assert.True(legacy.CanSyncData == current.Has(Permissions.DataSync), $"canSyncData lệch: {label}");
                Assert.True(legacy.Admin.SequenceEqual(current.Admin), $"admin lệch: {label}");

                foreach (var tab in legacy.Tabs)
                {
                    var (kpis, reports, alerts) = legacy.Filter(full[tab]);
                    var actual = await DashboardAsync(sender, tab, current);
                    Assert.True(kpis.SequenceEqual(actual.Kpis.Select(k => k.Code)), $"KPI {tab} lệch: {label}");
                    Assert.True(reports.SequenceEqual(actual.Reports.Select(r => r.Id)), $"báo cáo {tab} lệch: {label}");
                    Assert.True(alerts.SequenceEqual(actual.Alerts.Select(a => a.KpiCode!)), $"cảnh báo {tab} lệch: {label}");
                    compared++;
                }
            }
        }
        // Đối chứng: dữ liệu mẫu có đủ KPI, báo cáo để phép so có nghĩa. Cảnh báo luôn rỗng từ contract v1.10.
        Assert.NotEmpty(full["overview"].Kpis);
        Assert.NotEmpty(full["workforce"].Reports);
        Assert.True(compared > 300, $"chỉ so {compared} màn");
    }

    /// <summary>Test bắt buộc #2: chạy Up 2 lần không sinh trùng, không đổi stamp; Up → Down → Up ra cùng tập; Down chỉ thu hẹp.</summary>
    [Fact]
    public async Task Up_is_idempotent_and_down_only_narrows()
    {
        var roles = OldSubsets().Select((codes, i) => (Id: $"r{i:00}", Codes: codes)).ToList();
        roles.Add(("sys", ["admin:users", "admin:roles", "admin:audit", "data:sync"]));
        roles.Add(("odd", ["TAB:THROUGHPUT", "tab:bi-mat", " tab:finance"]));
        await PrepareAsync(roles);

        await MigrateAsync(Target);
        var first = await ClaimsAsync();
        var firstStamps = await StampsAsync();
        Assert.Equal(["admin:audit", "admin:roles", "admin:users", "data.sync"], first["sys"].Order(StringComparer.Ordinal));
        Assert.Equal(["TAB:THROUGHPUT", "tab:bi-mat", " tab:finance"], first["odd"]); // mã lạ giữ nguyên, không thành quyền
        Assert.All(first.Values, codes => Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count()));

        // Chạy lại đúng SQL của Up: xoá dòng lịch sử để EF chạy lại migration.
        await using (var db = NewContext())
            await db.Database.ExecuteSqlAsync($"DELETE FROM auth.__EFMigrationsHistory WHERE MigrationId = {Target}");
        await MigrateAsync(Target);
        AssertSame(first, await ClaimsAsync());
        Assert.Equal(firstStamps, await StampsAsync());

        // Down rồi Up lại ra đúng tập của lần Up đầu.
        await MigrateAsync(Before);
        var down = await ClaimsAsync();
        Assert.Equal(["admin:audit", "admin:roles", "admin:users", "data:sync"], down["sys"].Order(StringComparer.Ordinal));
        Assert.Equal(first["odd"], down["odd"]);
        foreach (var (id, codes) in roles.Where(r => r.Id.StartsWith('r')))
        {
            // Có cả hai phạm vi cũ thì v1.8 tính là mọi phòng; Down trả về đúng mã cũ tương đương.
            var expected = codes.Contains(LegacyAccessV18.WorkforceAll) ? codes.Where(c => c != LegacyAccessV18.WorkforceOwn) : codes;
            Assert.Equal(expected.Order(StringComparer.Ordinal), (down.GetValueOrDefault(id) ?? []).Order(StringComparer.Ordinal));
        }
        await MigrateAsync(Target);
        AssertSame(first, await ClaimsAsync());

        // Down của vai trò tinh chỉnh sau nâng cấp: mã cũ chỉ khi đủ mọi mã xem của nhánh (contract mục 4.4, sửa sau VAN_DIJK I1).
        string[] Views(string prefix) => PermissionCatalog.LeavesOf(prefix).Where(c => c.EndsWith(".view", StringComparison.Ordinal)).ToArray();
        await InsertRoleAsync("roro", [.. PermissionCatalog.LeavesOf("roro.")]); // đủ RoRo nhưng thiếu Sản lượng
        await InsertRoleAsync("tp", ["container.tp_monthly.view"]);
        await InsertRoleAsync("tpgap", [.. Views("container.tp_").Where(c => c != "container.tp_calls.view"), .. Views("roro.")]);
        await InsertRoleAsync("tpfull", [.. Views("container.tp_"), .. Views("roro.")]); // chỉ view, không export: vẫn đủ
        await InsertRoleAsync("scope", ["hr.scope.own"]);
        await InsertRoleAsync("hrgap", ["hr.scope.own", "hr.wf_headcount.view", "hr.wf_headcount.export"]);
        await InsertRoleAsync("hr", ["hr.scope.own", .. Views("hr.wf_")]);
        await InsertRoleAsync("hrnoscope", [.. Views("hr.wf_")]);
        await InsertRoleAsync("opgap", [.. Views("container.op_").Skip(1)]);
        await InsertRoleAsync("mix", [.. Views("finance."), .. Views("container.op_"), "data.sync", "finance.fn_unit.export"]);
        await MigrateAsync(Before);
        var narrowed = await ClaimsAsync();
        foreach (var id in new[] { "roro", "tp", "tpgap", "scope", "hrgap", "hrnoscope", "opgap" })
            Assert.False(narrowed.ContainsKey(id), $"{id}: {string.Join(", ", narrowed.GetValueOrDefault(id) ?? [])}");
        Assert.Equal(["tab:throughput"], narrowed["tpfull"]);
        Assert.Equal(["tab:workforce:own"], narrowed["hr"]);
        Assert.Equal(["data:sync", "tab:finance", "tab:operations"], narrowed["mix"].Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Test bắt buộc #3: sau Up, vai trò bị đổi có ConcurrencyStamp mới (vai trò không đổi giữ stamp); form mở từ trước nâng cấp lưu với
    /// stamp cũ thì 409. Chạy qua app thật: app tự migrate khi khởi động.
    /// </summary>
    [Fact]
    public async Task Changed_roles_get_a_new_stamp_and_stale_forms_conflict()
    {
        await PrepareAsync(
        [
            ("sys", ["admin:users", "admin:roles", "admin:audit", "data:sync"]),
            ("cu", [LegacyAccessV18.Finance]),
            ("le", ["tab:bi-mat"]),
        ], systemRoleId: "sys", names: new() { ["sys"] = Demo.SystemRole, ["cu"] = "Vai trò cũ", ["le"] = "Vai trò lạ" });

        var root = TestPaths.NewDirectory();
        var password = Secrets.NewPassword();
        try
        {
            await using var factory = new DvpApiFactory(root, _database, password) { SeedDemoUsers = false };
            var admin = await AdminApi.LoginAsync(factory);
            using var _ = admin.Session;
            Assert.Contains(Permissions.DataSync, Json.Strings((await admin.Session.MeAsync())["permissions"]));

            var old = await admin.RoleAsync("Vai trò cũ");
            Assert.Equal(PermissionCatalog.LeavesOf("finance."), Json.Strings(old["permissions"]));
            Assert.NotEqual("stamp-cu", (string?)old["concurrencyStamp"]);
            Assert.Equal("stamp-le", (string?)(await admin.RoleAsync("Vai trò lạ"))["concurrencyStamp"]);

            using var stale = await admin.Session.PutAsync($"/api/admin/roles/{old["id"]}",
                new { name = "Vai trò cũ", description = "", permissions = new[] { "finance.fn_summary.view" }, concurrencyStamp = "stamp-cu" });
            await Expect.Problem(stale, HttpStatusCode.Conflict, "concurrency_conflict");
        }
        finally
        {
            TestPaths.TryDelete(root);
        }
    }

    /// <summary>64 tập con của 6 mã số liệu cũ, gồm cả tập rỗng và mọi vai trò mẫu v1.8.</summary>
    private static List<string[]> OldSubsets() =>
        Enumerable.Range(0, 1 << LegacyAccessV18.DataCodes.Length)
            .Select(mask => LegacyAccessV18.DataCodes.Where((_, bit) => (mask & (1 << bit)) != 0).ToArray())
            .ToList();

    private AuthDbContext NewContext() => new(new DbContextOptionsBuilder<AuthDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", AuthDbContext.Schema))
        .Options);

    private async Task MigrateAsync(string target)
    {
        await using var db = NewContext();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    /// <summary>DB ở migration ngay trước Rbac3Level, với các vai trò và mã cũ đã cho. Stamp mỗi vai trò là "stamp-&lt;id&gt;".</summary>
    private async Task PrepareAsync(IEnumerable<(string Id, string[] Codes)> roles, string? systemRoleId = null, Dictionary<string, string>? names = null)
    {
        await MigrateAsync(Before);
        foreach (var (id, codes) in roles)
            await InsertRoleAsync(id, codes, names?.GetValueOrDefault(id), id == systemRoleId);
    }

    private async Task InsertRoleAsync(string id, string[] codes, string? name = null, bool system = false)
    {
        await using var db = NewContext();
        name ??= $"Vai trò {id}";
        var stamp = $"stamp-{id}";
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO auth.AspNetRoles (Id, Name, NormalizedName, Description, IsSystem, ConcurrencyStamp)
            VALUES ({id}, {name}, {name.ToUpperInvariant()}, {""}, {system}, {stamp})
            """);
        foreach (var code in codes)
            await db.Database.ExecuteSqlAsync($"INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue) VALUES ({id}, {"perm"}, {code})");
    }

    /// <summary>Mã của từng vai trò, theo thứ tự chèn (Id tăng dần). Vai trò không còn mã nào thì không có khoá.</summary>
    private async Task<Dictionary<string, List<string>>> ClaimsAsync()
    {
        await using var db = NewContext();
        var rows = await db.RoleClaims.AsNoTracking().Where(c => c.ClaimType == "perm").OrderBy(c => c.Id)
            .Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync();
        return rows.GroupBy(r => r.RoleId).ToDictionary(g => g.Key, g => g.Select(r => r.ClaimValue!).ToList());
    }

    private async Task<Dictionary<string, string?>> StampsAsync()
    {
        await using var db = NewContext();
        return await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.ConcurrencyStamp);
    }

    private static void AssertSame(Dictionary<string, List<string>> expected, Dictionary<string, List<string>> actual)
    {
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), actual.Keys.Order(StringComparer.Ordinal));
        foreach (var (id, codes) in expected)
            Assert.Equal(codes.Order(StringComparer.Ordinal), actual[id].Order(StringComparer.Ordinal));
    }

    private static async Task<DashboardDto> DashboardAsync(ISender sender, string tab, AccessScope scope)
    {
        var query = DashboardQuery.For(tab, new PeriodRequest("month", "2026", "11", null), scope)!;
        var result = await sender.Send(query);
        return result.Dashboard ?? throw new Xunit.Sdk.XunitException($"{tab}: {result.Error}");
    }
}
