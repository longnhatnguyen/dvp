using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc v1.16 #6 (contract mục 18.6): mỗi endpoint ghi mới chỉ mở cho đúng mã của nó. Người thử có mọi mã quản trị khác
/// (kể cả admin:users, admin:roles), trừ mã cần kiểm, nên 403 chứng minh không mã nào khác thay được. admin:settings kiểm ở
/// <see cref="SecuritySettingsTests.Settings_need_admin_settings_permission"/>; bất biến "6 mã admin:" ở <c>RbacAdminTests</c>.
/// </summary>
public sealed class NewAdminPermissionTests
{
    private static readonly string[] AllAdmin = ["admin:users", "admin:roles", "admin:audit", "admin:settings", "admin:org", "admin:groups"];

    private static async Task<ApiSession> WithoutAsync(DvpApiFactory factory, AdminApi admin, string missing)
    {
        var role = $"Thiếu {missing}";
        await admin.CreateRoleAsync(role, AllAdmin.Where(c => c != missing).ToArray());
        var userName = "thieu." + missing.Split(':')[1];
        var (_, temporary, _) = await admin.CreateUserAsync(userName, null, role);
        return (await AdminApi.ActivateAsync(factory, userName, temporary)).Session;
    }

    [Fact]
    public async Task Org_writes_need_admin_org()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using var session = await WithoutAsync(factory, admin, "admin:org");

        // Đọc thì được (có admin:users).
        Assert.Equal(8, (await session.GetArrayAsync("/api/admin/departments")).Count);
        Assert.Equal(5, (await session.GetArrayAsync("/api/admin/positions")).Count);

        foreach (var catalog in new[] { "departments", "positions" })
        {
            using (var create = await session.PostAsync($"/api/admin/{catalog}", new { code = "MOI", name = "Mục mới" }))
                await Expect.Problem(create, HttpStatusCode.Forbidden, "forbidden");
            var code = catalog == "departments" ? "KTCT" : "NV";
            using (var update = await session.PutAsync($"/api/admin/{catalog}/{code}", new { name = "Đổi tên", active = false }))
                await Expect.Problem(update, HttpStatusCode.Forbidden, "forbidden");
        }
        var departments = Json.Objects(await admin.Session.GetArrayAsync("/api/admin/departments")).ToList();
        Assert.Equal(8, departments.Count);
        Assert.True((bool)departments.Single(d => (string?)d["code"] == "KTCT")["active"]!);
        Assert.Equal(5, (await admin.Session.GetArrayAsync("/api/admin/positions")).Count);
    }

    [Fact]
    public async Task Group_writes_need_admin_groups()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var group = await admin.CreateGroupOkAsync("Trực ca", ["Khai thác"], [Demo.TaiChinh]);
        using var session = await WithoutAsync(factory, admin, "admin:groups");
        var other = new AdminApi(session);

        // Đọc được (có admin:users), ghi thì không.
        Assert.Single(await other.GroupsAsync());
        using (var create = await other.CreateGroupAsync("Nhóm khác", ["Khai thác"], [Demo.Bgd]))
            await Expect.Problem(create, HttpStatusCode.Forbidden, "forbidden");
        using (var update = await other.UpdateGroupAsync("Trực ca", userNames: [Demo.TaiChinh, Demo.Bgd]))
            await Expect.Problem(update, HttpStatusCode.Forbidden, "forbidden");
        using (var delete = await session.DeleteAsync($"/api/admin/groups/{group["id"]}"))
            await Expect.Problem(delete, HttpStatusCode.Forbidden, "forbidden");
        var after = Assert.Single(await admin.GroupsAsync())!.AsObject();
        Assert.Equal([Demo.TaiChinh], Json.Objects(after["members"]).Select(m => (string)m["userName"]!));
    }
}
