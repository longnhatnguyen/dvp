using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Seed theo contract mục 4 (vai trò mẫu chỉ seed lần đầu) và mục 9 (mật khẩu, Production).</summary>
public sealed class SeedTests
{
    [Fact]
    public async Task Deleted_renamed_or_edited_sample_roles_stay_that_way_after_restart()
    {
        var directory = TestPaths.NewDirectory();
        var database = TestDatabase.NewName();
        var password = Secrets.NewPassword();
        try
        {
            await using (var first = new DvpApiFactory(directory, database, password))
            {
                var admin = await AdminApi.LoginAsync(first);
                using var _ = admin.Session;
                // "Nhân sự" đang có người dùng: chuyển nhansu sang vai trò khác rồi mới xoá được.
                using (var move = await admin.UpdateUserAsync(Demo.NhanSu, roleNames: ["Ban Giám đốc"]))
                    await Expect.Status(move, HttpStatusCode.OK);
                using (var delete = await admin.Session.DeleteAsync($"/api/admin/roles/{await admin.RoleIdAsync("Nhân sự")}"))
                    await Expect.Status(delete, HttpStatusCode.NoContent);
                using (var rename = await admin.UpdateRoleAsync("Khai thác", newName: "Khai thác cảng", permissions: ["container.tp_mix.view"]))
                    await Expect.Status(rename, HttpStatusCode.OK);
            }

            await using var second = new DvpApiFactory(directory, database, password);
            var restarted = await AdminApi.LoginAsync(second);
            using var __ = restarted.Session;
            var names = Json.Objects(await restarted.RolesAsync()).Select(r => (string)r["name"]!).ToList();

            Assert.DoesNotContain("Nhân sự", names);
            Assert.DoesNotContain("Khai thác", names);
            Assert.Equal(["container.tp_mix.view"], Json.Strings((await restarted.RoleAsync("Khai thác cảng"))["permissions"]));
            Assert.Equal(7, names.Count); // 8 vai trò mẫu (v1.21 thêm "Bảo vệ") trừ "Nhân sự" đã xoá
            // Tài khoản demo đã có thì không seed lại, kể cả vai trò của nó.
            using var nhanSu = new ApiSession(second);
            Assert.Equal(["Ban Giám đốc"], Json.Strings((await nhanSu.LoginAsync(Demo.NhanSu, password))["roles"]));
        }
        finally
        {
            TestPaths.TryDelete(directory);
            await TestDatabase.DropAsync(database);
        }
    }

    [Fact]
    public async Task Admin_password_prefers_Seed_AdminPassword_over_DemoPassword()
    {
        await using var factory = new DvpApiFactory { AdminPassword = Secrets.NewPassword() };
        using var session = new ApiSession(factory);

        using (var demo = await session.PostLoginAsync(Demo.Admin, factory.DemoPassword))
            await Expect.Problem(demo, HttpStatusCode.Unauthorized, "invalid_credentials");
        await session.LoginAsync(Demo.Admin, factory.AdminPassword!);
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
    }

    [Fact]
    public async Task Production_seeds_only_admin_and_it_must_change_password()
    {
        await using var factory = new DvpApiFactory { Environment = "Production", SeedDemoUsers = false, AdminPassword = Secrets.NewPassword() };
        // Production: cookie luôn Secure, nên đi qua https như trình duyệt thật.
        using var session = new ApiSession(factory, https: true);

        using (var login = await session.PostLoginAsync(Demo.Admin, factory.AdminPassword!))
        {
            await Expect.Status(login, HttpStatusCode.OK);
            Assert.True((bool)(await Json.ReadObjectAsync(login))["mustChangePassword"]!);
            Assert.Contains("secure", login.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("dvp.auth=")).ToLowerInvariant());
        }
        foreach (var demo in new[] { Demo.Bgd, Demo.NhanSu })
        {
            using var other = new ApiSession(factory, https: true);
            using var response = await other.PostLoginAsync(demo, factory.DemoPassword);
            await Expect.Problem(response, HttpStatusCode.Unauthorized, "invalid_credentials");
        }
    }

    [Fact]
    public async Task Production_without_accounts_and_admin_password_refuses_to_start()
    {
        await using var factory = new DvpApiFactory { Environment = "Production", SeedDemoUsers = false };

        var error = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("Seed__AdminPassword", error.ToString());
    }
}
