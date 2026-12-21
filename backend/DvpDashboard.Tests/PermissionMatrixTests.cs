using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc #2: 6 tài khoản demo × 5 tab, cùng MeDto của từng tài khoản (contract mục 4, 5, 9).</summary>
public sealed class PermissionMatrixTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    public static TheoryData<string> Accounts => Demo.AccountNames();

    [Theory]
    [MemberData(nameof(Accounts))]
    public async Task Demo_account_gets_exactly_the_tabs_in_contract(string userName)
    {
        var expected = Demo.Get(userName);
        using var session = new ApiSession(factory);
        var loginMe = await session.LoginAsync(userName, factory.DemoPassword);
        var me = await session.MeAsync();

        Assert.Equal(userName, (string?)me["userName"]);
        Assert.Equal(userName, (string?)loginMe["userName"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)me["fullName"]));
        Assert.False((bool)me["mustChangePassword"]!);
        Assert.Equal(expected.Tabs, Json.Strings(me["tabs"]));
        Assert.Equal(expected.WorkforceScope, (string?)me["workforceScope"]);
        Assert.Equal(expected.Admin, Json.Strings(me["admin"]));
        Assert.Equal(expected.Modules, Json.Strings(me["modules"]));
        Assert.Equal(expected.Permissions, Json.Strings(me["permissions"]));
        Assert.Equal(expected.Roles.Order(), Json.Strings(me["roles"]).Order());
        if (expected.DepartmentCode is null)
        {
            Assert.Null(me["department"]);
        }
        else
        {
            Assert.Equal(expected.DepartmentCode, (string?)me["department"]?["code"]);
            Assert.Equal(Demo.Departments[expected.DepartmentCode], (string?)me["department"]?["name"]);
        }

        foreach (var tab in Demo.Tabs)
        {
            using var response = await session.GetAsync(Demo.Url(tab));
            // v1.20 mục 21.3: màn Đang phát triển chưa có số liệu, 404 với mọi người kể cả người có quyền.
            if (Demo.IsComingSoon(tab))
                await Expect.Problem(response, HttpStatusCode.NotFound, "not_found");
            else if (expected.Tabs.Contains(tab))
            {
                await Expect.Status(response, HttpStatusCode.OK);
                Assert.Equal(tab, (string?)(await Json.ReadObjectAsync(response))["tab"]);
            }
            else
            {
                await Expect.Problem(response, HttpStatusCode.Forbidden, "forbidden_tab");
            }
        }
    }

    [Fact]
    public async Task Admin_without_data_tabs_still_reaches_admin_pages_only()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Admin, factory.DemoPassword);

        await session.GetArrayAsync("/api/admin/users");
        await session.GetArrayAsync("/api/admin/roles");
        await session.GetObjectAsync("/api/admin/permissions"); // v1.9: cây quyền
        await session.GetObjectAsync("/api/admin/audit");

        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        foreach (var url in new[] { "/api/admin/users", "/api/admin/roles", "/api/admin/permissions", "/api/admin/audit" })
        {
            using var response = await bgd.GetAsync(url);
            await Expect.Problem(response, HttpStatusCode.Forbidden, "forbidden");
        }
    }

    [Fact]
    public async Task Unknown_tab_returns_404_before_permission_check()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.NhanSu, factory.DemoPassword);

        using var response = await session.GetAsync("/api/dashboard/khong-co");

        await Expect.Problem(response, HttpStatusCode.NotFound, "not_found");
    }
}
