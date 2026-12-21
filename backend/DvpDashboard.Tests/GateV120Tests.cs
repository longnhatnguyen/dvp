using System.Net;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DvpDashboard.Tests;

/// <summary>Contract v1.20 mục 21: module Quản lý vào ra (Đang phát triển) có mã quyền và màn, chưa có số liệu.</summary>
public sealed class GateModuleTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    [Fact]
    public async Task Permission_tree_has_gate_module_after_opr_with_its_codes()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var tree = await admin.Session.GetObjectAsync("/api/admin/permissions");

        var gate = Json.Objects(tree["modules"]).Single(m => (string?)m["code"] == "gate");
        Assert.Equal("Quản lý vào ra", (string?)gate["name"]);
        var screen = Assert.Single(Json.Objects(gate["screens"]));
        Assert.Equal("gate", (string?)screen["code"]);
        Assert.Equal(["gate.gt_summary", "gate.gt_trucks", "gate.gt_containers"],
            Json.Objects(screen["reports"]).Select(r => (string)r["code"]!));
    }

    [Fact]
    public async Task Gate_only_user_sees_gate_tab_and_module_but_dashboard_is_404()
    {
        using var session = await Rbac.UserWithAsync(factory, "chi.gate", null, [.. Rbac.LeavesOf("gate.")]);
        var me = await session.MeAsync();

        Assert.Equal(["overview", "gate"], Json.Strings(me["tabs"]));
        Assert.Equal(["gate"], Json.Strings(me["modules"]));

        // Chưa có số liệu: 404 như màn lạ (mục 21.3), không có handler giả.
        using (var dashboard = await session.GetAsync($"/api/dashboard/gate?{Demo.Nov2026}"))
            await Expect.Problem(dashboard, HttpStatusCode.NotFound, "not_found");
        using (var live = await session.GetAsync("/api/live/gate"))
            await Expect.Problem(live, HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Dashboard_gate_is_404_even_without_permission()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.NhanSu, factory.DemoPassword);

        using var response = await session.GetAsync($"/api/dashboard/gate?{Demo.Nov2026}");

        await Expect.Problem(response, HttpStatusCode.NotFound, "not_found");
    }
}

/// <summary>Migration Auth v1.20: vai trò có container.tp_summary.view nhận mọi mã gate.*, chạy lại không trùng, Down thu hẹp.</summary>
public sealed class GatePermissionMigrationTests : IAsyncLifetime
{
    private const string Before = "20261221020205_OpsPermissionsV119";
    private const string Target = "20261221090000_GatePermissionsV120";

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

    private async Task InsertRoleAsync(string id, params string[] codes)
    {
        await using var db = Auth();
        var name = $"Vai trò {id}";
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO auth.AspNetRoles (Id, Name, NormalizedName, Description, IsSystem, ConcurrencyStamp)
            VALUES ({id}, {name}, {name.ToUpperInvariant()}, {""}, {false}, {"stamp-" + id})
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
    public async Task Roles_with_tp_summary_get_gate_codes_once()
    {
        await MigrateAsync(Before);
        await InsertRoleAsync("tp", "container.tp_summary.view");
        await InsertRoleAsync("rr", "roro.rr_summary.view");                          // không có tp_summary: không nhận
        await InsertRoleAsync("tp-upper", "CONTAINER.TP_SUMMARY.VIEW");              // khác hoa thường: không phải mã đó (BIN2)
        await InsertRoleAsync("partial", "container.tp_summary.view", "gate.gt_trucks.view"); // đã có 1 mã: không chèn trùng
        var before = await StampsAsync();

        await MigrateAsync(Target);
        var claims = await ClaimsAsync();
        var gate = Rbac.LeavesOf("gate.");
        Assert.Equal(5, gate.Length);

        Assert.Equal(Sorted(["container.tp_summary.view", .. gate]), claims["tp"]);
        Assert.Equal(["roro.rr_summary.view"], claims["rr"]);
        Assert.Equal(["CONTAINER.TP_SUMMARY.VIEW"], claims["tp-upper"]);
        Assert.Equal(Sorted(["container.tp_summary.view", .. gate]), claims["partial"]);

        var after = await StampsAsync();
        foreach (var changed in new[] { "tp", "partial" }) Assert.NotEqual(before[changed], after[changed]);
        foreach (var same in new[] { "rr", "tp-upper" }) Assert.Equal(before[same], after[same]);

        // Chạy lại Up: không trùng, không đổi stamp.
        await using (var db = Auth())
            await db.Database.ExecuteSqlAsync($"DELETE FROM auth.__EFMigrationsHistory WHERE MigrationId = {Target}");
        await MigrateAsync(Target);
        Assert.Equal(claims, await ClaimsAsync());
        Assert.Equal(after, await StampsAsync());

        // Down xoá đúng các mã gate.*.
        await MigrateAsync(Before);
        var down = await ClaimsAsync();
        Assert.Equal(["container.tp_summary.view"], down["tp"]);
        Assert.Equal(["container.tp_summary.view"], down["partial"]);
        Assert.DoesNotContain(down.Values.SelectMany(c => c), c => c.StartsWith("gate.", StringComparison.Ordinal));
    }

    private static List<string> Sorted(IEnumerable<string> codes) => codes.Order(StringComparer.Ordinal).ToList();
}
