using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;
using Xunit.Abstractions;

namespace DvpDashboard.Tests;

/// <summary>
/// Contract v1.9 mục 4, 6: cây quyền, validate quyền của vai trò, luật chống leo thang giữ theo tiền tố admin:, cookie không phình.
/// Test bắt buộc mục 16 #6, #7, #11, #12.
/// </summary>
public sealed class RbacAdminTests(DvpApiFactory factory, ITestOutputHelper output) : IClassFixture<DvpApiFactory>
{
    /// <summary>Test bắt buộc #12: mọi mã lá trong cây là mã validate nhận, và ngược lại; bulk không có mã; cần admin:roles.</summary>
    [Fact]
    public async Task Permission_tree_leaves_are_exactly_the_catalog()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var tree = await admin.Session.GetObjectAsync("/api/admin/permissions");

        Assert.Equal(["view", "export", "detail"], Json.Objects(tree["actions"]).Select(a => (string)a["code"]!));
        Assert.Equal("coming_soon", (string?)Json.Objects(tree["actions"]).Single(a => (string?)a["code"] == "detail")["status"]);
        var modules = Json.Objects(tree["modules"]).ToList();
        Assert.Equal(["container", "roro", "opc", "opr", "gate", "bulk", "finance", "hr"], modules.Select(m => (string)m["code"]!));
        var bulk = modules.Single(m => (string?)m["code"] == "bulk");
        Assert.Equal("coming_soon", (string?)bulk["status"]);
        Assert.Empty(Json.Objects(bulk["screens"]));
        Assert.Equal(["throughput", "operations"],
            Json.Objects(modules[0]["screens"]).Select(s => (string)s["code"]!));

        var leaves = Leaves(tree).ToList();
        Assert.Equal(Rbac.All, leaves);
        Assert.Equal(95, leaves.Count); // v1.20: +5 mã gate.*
        Assert.DoesNotContain(leaves, c => c.StartsWith("bulk", StringComparison.Ordinal));
        // Bất biến của luật chống leo thang: chỉ 6 mã quản trị (v1.16) bắt đầu bằng "admin:".
        Assert.Equal(Rbac.AdminCodes, leaves.Where(c => c.StartsWith("admin:", StringComparison.Ordinal)));

        // Mọi mã lá validate nhận (2 phạm vi Nhân sự không đi cùng nhau được nên tách 2 vai trò).
        var withAll = leaves.Where(c => c != Rbac.ScopeOwn).ToArray();
        var created = await admin.CreateRoleAsync("Toàn bộ cây", withAll);
        Assert.Equal(withAll, Json.Strings(created["permissions"]));
        var own = await admin.CreateRoleAsync("Phạm vi phòng", Rbac.ScopeOwn);
        Assert.Equal([Rbac.ScopeOwn], Json.Strings(own["permissions"]));

        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        using var forbidden = await bgd.GetAsync("/api/admin/permissions");
        await Expect.Problem(forbidden, HttpStatusCode.Forbidden, "forbidden");
    }

    /// <summary>Test bắt buộc #6: từng ví dụ ở bảng validate (contract mục 6).</summary>
    [Theory]
    [InlineData("Quyền không có trong danh mục", "tab:throughput")]
    [InlineData("Quyền không có trong danh mục", "data:sync")]
    [InlineData("Quyền không có trong danh mục", "Container.tp_monthly.view")]
    [InlineData("Quyền không có trong danh mục", " container.tp_monthly.view")]
    [InlineData("Quyền không có trong danh mục", "container.tp_monthly.view ")]
    [InlineData("Quyền không có trong danh mục", "container.tp_summary.export")]
    [InlineData("Quyền không có trong danh mục", "container.tp_monthly.detail")]
    [InlineData("Quyền không có trong danh mục", "bulk.x.view")]
    [InlineData("Quyền không có trong danh mục", "container.*")]
    [InlineData("Quyền không có trong danh mục", "container.tp_monthly")]
    [InlineData("Quyền không có trong danh mục", "tab:workforce:all")]
    [InlineData("Quyền xuất Excel cần quyền xem cùng báo cáo", "container.tp_mix.export")]
    [InlineData("Không chọn cùng lúc", "hr.scope.all", "hr.scope.own")]
    [InlineData("Quyền Nhân sự cần chọn phạm vi", "hr.wf_summary.view")]
    [InlineData("Quyền Nhân sự cần chọn phạm vi", "hr.wf_headcount.view", "hr.wf_headcount.export")]
    public async Task Invalid_permissions_are_rejected(string message, params string[] permissions)
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using var response = await admin.Session.PostAsync("/api/admin/roles",
            new { name = "Vai trò sai", description = "", permissions });
        var problem = await Expect.ValidationError(response, "permissions");
        var errors = Json.Strings(problem["errors"]!["permissions"]);
        Assert.Contains(errors, e => e.StartsWith(message, StringComparison.Ordinal));
        if (message.StartsWith("Quyền không có", StringComparison.Ordinal) || message.StartsWith("Quyền xuất", StringComparison.Ordinal))
            Assert.Contains(errors, e => e.Contains(permissions[0].Trim(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task Null_permission_is_rejected_and_listed()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using var response = await admin.Session.PostAsync("/api/admin/roles",
            new { name = "Vai trò null", description = "", permissions = new string?[] { "container.tp_mix.view", null } });
        var problem = await Expect.ValidationError(response, "permissions");
        Assert.Contains(Json.Strings(problem["errors"]!["permissions"]), e => e.Contains("null", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Duplicates_merge_empty_list_and_lone_scope_are_valid_and_own_scope_needs_department()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var dup = await admin.CreateRoleAsync("Trùng mã", "container.tp_mix.view", "container.tp_mix.view", "container.tp_mix.export");
        Assert.Equal(["container.tp_mix.view", "container.tp_mix.export"], Json.Strings(dup["permissions"]));
        Assert.Empty(Json.Strings((await admin.CreateRoleAsync("Rỗng"))["permissions"]));
        Assert.Equal([Rbac.ScopeAll], Json.Strings((await admin.CreateRoleAsync("Chỉ phạm vi", Rbac.ScopeAll))["permissions"]));

        await admin.CreateRoleAsync("Lương phòng", Rbac.ScopeOwn, "hr.wf_summary.view");
        var roleId = await admin.RoleIdAsync("Lương phòng");
        using var response = await admin.Session.PostAsync("/api/admin/users",
            new { userName = "khongphong", fullName = "Không phòng", departmentCode = (string?)null, roleIds = new[] { roleId } });
        await Expect.ValidationError(response, "departmentCode");
    }

    /// <summary>Test bắt buộc #7: luật chống leo thang vẫn dựa trên tiền tố admin:.</summary>
    [Fact]
    public async Task Admin_prefix_rules_still_block_escalation_but_data_codes_are_accepted()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Trợ lý tài khoản", "admin:users");
        await admin.CreateRoleAsync("Trợ lý vai trò", "admin:roles");
        var (_, t1, _) = await admin.CreateUserAsync("troly.tk", null, "Trợ lý tài khoản");
        var (_, t2, _) = await admin.CreateUserAsync("troly.vt", null, "Trợ lý vai trò");
        await admin.CreateUserAsync("nguoi.thuong", null, "Khai thác");
        using var users = (await AdminApi.ActivateAsync(factory, "troly.tk", t1)).Session;
        using var roles = (await AdminApi.ActivateAsync(factory, "troly.vt", t2)).Session;

        // admin:users gán vai trò có admin:* → 403.
        var assistant = new AdminApi(users);
        using (var grant = await assistant.UpdateUserAsync("nguoi.thuong", roleNames: ["Khai thác", Demo.SystemRole]))
            await Expect.Problem(grant, HttpStatusCode.Forbidden, "forbidden");

        // admin:roles tạo vai trò có admin:* → 403.
        using (var create = await roles.PostAsync("/api/admin/roles",
                   new { name = "Lén quản trị", description = "", permissions = new[] { "container.tp_mix.view", "admin:audit" } }))
            await Expect.Problem(create, HttpStatusCode.Forbidden, "forbidden");

        // admin:roles tạo vai trò toàn quyền số liệu + data.sync → 201 (chấp nhận, contract mục 6).
        var everything = Rbac.All.Where(c => c != Rbac.ScopeOwn && !c.StartsWith("admin:", StringComparison.Ordinal)).ToArray();
        using (var data = await roles.PostAsync("/api/admin/roles", new { name = "Toàn quyền số liệu", description = "", permissions = everything }))
        {
            await Expect.Status(data, HttpStatusCode.Created);
            Assert.Equal(everything, Json.Strings((await Json.ReadObjectAsync(data))["permissions"]));
        }
    }

    /// <summary>Test bắt buộc #11: tài khoản có cả 90 mã (v1.19), tổng độ dài header Set-Cookie sau đăng nhập dưới 8 KB.</summary>
    [Fact]
    public async Task Session_cookie_with_every_permission_stays_small()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync("Mọi mã trừ phòng mình", Rbac.All.Where(c => c != Rbac.ScopeOwn).ToArray());
        await admin.CreateRoleAsync("Chỉ phòng mình", Rbac.ScopeOwn);
        var (_, temporary, _) = await admin.CreateUserAsync("du.49.ma", "KTVT", "Mọi mã trừ phòng mình", "Chỉ phòng mình");
        var (session, password) = await AdminApi.ActivateAsync(factory, "du.49.ma", temporary);
        session.Dispose();

        using var fresh = new ApiSession(factory);
        using var login = await fresh.PostLoginAsync("du.49.ma", password);
        await Expect.Status(login, HttpStatusCode.OK);
        var me = await Json.ReadObjectAsync(login);
        Assert.Equal(Rbac.All, Json.Strings(me["permissions"]));

        var cookies = login.Headers.GetValues("Set-Cookie").ToList();
        var total = cookies.Sum(c => "Set-Cookie: ".Length + c.Length + 2);
        output.WriteLine($"Set-Cookie: {cookies.Count} header, tổng {total} byte ({string.Join(", ", cookies.Select(c => c.Length))}).");
        Assert.True(total < 8 * 1024, $"Set-Cookie dài {total} byte.");
    }

    private static IEnumerable<string> Leaves(JsonObject tree) =>
        Json.Objects(tree["modules"]).SelectMany(m =>
                Json.Objects(m["screens"]).SelectMany(s => Json.Objects(s["reports"]))
                    .SelectMany(r => Json.Objects(r["permissions"]).Select(p => (string)p["code"]!))
                    .Concat(m["scope"] is JsonArray scope ? Json.Objects(scope).Select(p => (string)p["code"]!) : []))
            .Concat(Json.Objects(tree["groups"]).SelectMany(g => Json.Objects(g["permissions"]).Select(p => (string)p["code"]!)));
}

/// <summary>Test bắt buộc #8: đồng bộ cần đúng data.sync; số của chuyến theo màn xem được (contract mục 12, 12.3).</summary>
public sealed class RbacSyncTests
{
    [Fact]
    public async Task Sync_needs_data_sync_and_vessel_numbers_follow_the_screens()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        factory.Tos.Roro.Add(new(new DateOnly(2026, 11, 10), "SHIPA2026", "MSC", "DS", "1", 7, 12m, 0m));

        using var syncOnly = await Rbac.UserWithAsync(factory, "chi.dongbo", null, Rbac.DataSync);
        using (var run = await syncOnly.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Status(run, HttpStatusCode.OK);
        await syncOnly.GetObjectAsync("/api/sync/runs");
        var hidden = Json.Objects((await syncOnly.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single();
        Assert.Null(hidden["teu"]);
        Assert.Null(hidden["roroUnits"]);
        var syncMe = await syncOnly.MeAsync();
        Assert.True((bool)syncMe["canSyncData"]!);
        Assert.Equal([Rbac.DataSync], Json.Strings(syncMe["permissions"]));
        Assert.Empty(Json.Strings(syncMe["tabs"]));
        Assert.Empty(Json.Strings(syncMe["modules"]));

        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        foreach (var url in new[] { "/api/sync/runs", "/api/sync/vessels" })
        {
            using var response = await bgd.GetAsync(url);
            await Expect.Problem(response, HttpStatusCode.Forbidden, "forbidden");
        }
        using (var post = await bgd.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Problem(post, HttpStatusCode.Forbidden, "forbidden");
        using (var put = await bgd.PutAsync("/api/sync/vessels/SHIPA2026/period", new { period = "2026-10", reason = "thử quyền" }))
            await Expect.Problem(put, HttpStatusCode.Forbidden, "forbidden");

        using var container = await Rbac.UserWithAsync(factory, "dongbo.cont", null, Rbac.DataSync, "container.tp_monthly.view");
        var seesTeu = Json.Objects((await container.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single();
        Assert.Equal(10, (int?)seesTeu["teu"]);
        Assert.Null(seesTeu["roroUnits"]);
        Assert.Null(seesTeu["roroTonnes"]);

        using var roro = await Rbac.UserWithAsync(factory, "dongbo.roro", null, Rbac.DataSync, "roro.rr_summary.view");
        var seesRoro = Json.Objects((await roro.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single();
        Assert.Null(seesRoro["teu"]);
        Assert.Null(seesRoro["boxes"]);
        Assert.Equal(7, (int?)seesRoro["roroUnits"]);
        using (var put = await roro.PutAsync("/api/sync/vessels/SHIPA2026/period", new { period = "2026-10", reason = "Làm hàng tháng 10" }))
        {
            await Expect.Status(put, HttpStatusCode.OK);
            var visit = await Json.ReadObjectAsync(put);
            Assert.Null(visit["teu"]);
            Assert.Equal(7, (int?)visit["roroUnits"]);
        }
    }
}

/// <summary>Test bắt buộc #9: gỡ quyền một báo cáo có hiệu lực trên phiên cũ sau khoảng làm mới claims (test đặt 0 giây).</summary>
public sealed class RbacRefreshTests(FastClaimsRefreshFactory factory) : IClassFixture<FastClaimsRefreshFactory>
{
    [Fact]
    public async Task Removing_a_report_view_drops_it_from_the_next_response()
    {
        using var user = await Rbac.UserWithAsync(factory, "go.quyen", null, "container.tp_monthly.view", "container.tp_mix.view");
        Assert.Equal(["tp_monthly", "tp_mix"], Json.ReportIds(await user.GetObjectAsync($"/api/dashboard/throughput?{Demo.Nov2026}")));

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var update = await admin.UpdateRoleAsync("Vai trò go.quyen", permissions: ["container.tp_mix.view"]))
            await Expect.Status(update, HttpStatusCode.OK);

        Assert.Equal(["tp_mix"], Json.ReportIds(await user.GetObjectAsync($"/api/dashboard/throughput?{Demo.Nov2026}")));
        Assert.Empty(Json.ReportIds(await user.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}")));
    }
}
