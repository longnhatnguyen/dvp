using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// concurrencyStamp (contract mục 6): admin lưu form đã cũ không được âm thầm ghi đè thay đổi của người khác.
/// Hai phiên admin đóng vai hai người mở cùng một form. Mỗi test sửa một tài khoản hoặc vai trò khác nhau.
/// </summary>
public sealed class ConcurrencyStampTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private static string Stamp(JsonObject dto)
    {
        var stamp = (string?)dto["concurrencyStamp"];
        Assert.False(string.IsNullOrWhiteSpace(stamp), $"Thiếu concurrencyStamp: {dto.ToJsonString()}");
        return stamp!;
    }

    private static object UserBody(JsonObject user, string? departmentCode, string? stamp) => new
    {
        fullName = (string?)user["fullName"],
        departmentCode,
        roleIds = Json.Objects(user["roles"]).Select(r => (string)r["id"]!).ToArray(),
        concurrencyStamp = stamp,
    };

    [Fact]
    public async Task Stale_user_form_is_rejected_and_fresh_one_saves()
    {
        var adminA = await AdminApi.LoginAsync(factory);
        var adminB = await AdminApi.LoginAsync(factory);
        using var a = adminA.Session;
        using var b = adminB.Session;
        var formA = await adminA.UserAsync(Demo.KhaiThac);
        var formB = await adminB.UserAsync(Demo.KhaiThac);
        var original = Stamp(formA);
        Assert.Equal(original, Stamp(formB));

        using (var saveB = await b.PutAsync($"/api/admin/users/{formB["id"]}", UserBody(formB, "KTB", original)))
        {
            await Expect.Status(saveB, HttpStatusCode.OK);
            Assert.NotEqual(original, Stamp(await Json.ReadObjectAsync(saveB)));
        }

        // A lưu form mở từ trước khi B sửa.
        using (var staleA = await a.PutAsync($"/api/admin/users/{formA["id"]}", UserBody(formA, "KTCT", original)))
            await Expect.Problem(staleA, HttpStatusCode.Conflict, "concurrency_conflict");
        Assert.Equal("KTB", (string?)(await adminA.UserAsync(Demo.KhaiThac))["department"]?["code"]);

        using (var missing = await a.PutAsync($"/api/admin/users/{formA["id"]}", UserBody(formA, "KTCT", null)))
            await Expect.ValidationError(missing, "concurrencyStamp");

        var fresh = await adminA.UserAsync(Demo.KhaiThac);
        using var saveA = await a.PutAsync($"/api/admin/users/{fresh["id"]}", UserBody(fresh, "KTCT", Stamp(fresh)));
        await Expect.Status(saveA, HttpStatusCode.OK);
        Assert.NotEqual(Stamp(fresh), Stamp(await Json.ReadObjectAsync(saveA)));
    }

    [Fact]
    public async Task Stale_role_form_is_rejected_and_fresh_one_saves()
    {
        var adminA = await AdminApi.LoginAsync(factory);
        var adminB = await AdminApi.LoginAsync(factory);
        using var a = adminA.Session;
        using var b = adminB.Session;
        const string name = "Khai thác";
        var formA = await adminA.RoleAsync(name);
        var original = Stamp(formA);

        object Body(string[] permissions, string? stamp) =>
            new { name, description = (string?)formA["description"], permissions, concurrencyStamp = stamp };

        // B gỡ quyền throughput; A lưu form cũ sẽ âm thầm cấp lại nếu không có stamp.
        using (var saveB = await b.PutAsync($"/api/admin/roles/{formA["id"]}", Body(["container.op_dwell.view"], original)))
        {
            await Expect.Status(saveB, HttpStatusCode.OK);
            Assert.NotEqual(original, Stamp(await Json.ReadObjectAsync(saveB)));
        }
        using (var staleA = await a.PutAsync($"/api/admin/roles/{formA["id"]}", Body(["container.tp_mix.view", "container.op_dwell.view"], original)))
            await Expect.Problem(staleA, HttpStatusCode.Conflict, "concurrency_conflict");
        Assert.Equal(["container.op_dwell.view"], Json.Strings((await adminA.RoleAsync(name))["permissions"]));

        using (var missing = await a.PutAsync($"/api/admin/roles/{formA["id"]}", Body(["container.op_dwell.view"], null)))
            await Expect.ValidationError(missing, "concurrencyStamp");

        var fresh = await adminA.RoleAsync(name);
        using var saveA = await a.PutAsync($"/api/admin/roles/{fresh["id"]}", Body(["container.tp_mix.view", "container.op_dwell.view"], Stamp(fresh)));
        await Expect.Status(saveA, HttpStatusCode.OK);
        Assert.NotEqual(Stamp(fresh), Stamp(await Json.ReadObjectAsync(saveA)));
    }

    [Fact]
    public async Task Disable_enable_and_reset_password_change_user_stamp()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var id = await admin.UserIdAsync(Demo.NhanSu);
        var seen = new List<string> { Stamp(await admin.UserAsync(Demo.NhanSu)) };

        foreach (var (action, status) in new[] { ("disable", HttpStatusCode.NoContent), ("enable", HttpStatusCode.NoContent), ("reset-password", HttpStatusCode.OK) })
        {
            using (var response = await admin.Session.PostAsync($"/api/admin/users/{id}/{action}"))
                await Expect.Status(response, status);
            var stamp = Stamp(await admin.UserAsync(Demo.NhanSu));
            Assert.DoesNotContain(stamp, seen);
            seen.Add(stamp);
        }
    }
}
