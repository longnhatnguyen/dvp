using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Trên SQL Server, transaction Serializable cùng đọc rồi cùng ghi sẽ deadlock (lỗi 1205 → 500). Thao tác quản trị tuần tự
/// hoá bằng khoá ứng dụng (AdminWriteLock) nên chạy song song không bao giờ ra 500, và bất biến "còn ít nhất 1 admin hệ thống
/// hoạt động" vẫn giữ khi hai admin cuối cùng khoá lẫn nhau cùng lúc.
/// </summary>
public sealed class AdminConcurrencyTests
{
    [Fact]
    public async Task Parallel_admin_writes_never_fail_with_server_error()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var ids = new List<string>();
        foreach (var name in new[] { Demo.Bgd, Demo.KhaiThac, Demo.KyThuat, Demo.TaiChinh, Demo.NhanSu })
            ids.Add(await admin.UserIdAsync(name));

        // Đọc trước mọi thứ cần cho body, để chỉ các request ghi chạy song song (không có bước đọc của test xen vào giữa).
        var bgd = await admin.UserAsync(Demo.Bgd);
        var role = await admin.RoleAsync("Nhân sự");
        var roleIds = new[] { await admin.RoleIdAsync("Ban Giám đốc"), (string)role["id"]! };

        var requests = new List<Task<HttpResponseMessage>>();
        foreach (var id in ids)
        {
            requests.Add(admin.Session.PostAsync($"/api/admin/users/{id}/reset-password"));
            requests.Add(admin.Session.PostAsync($"/api/admin/users/{id}/disable"));
        }
        requests.Add(admin.Session.PutAsync($"/api/admin/users/{bgd["id"]}", new
        {
            fullName = (string?)bgd["fullName"], departmentCode = (string?)bgd["department"]?["code"], roleIds,
            concurrencyStamp = (string?)bgd["concurrencyStamp"],
        }));
        requests.Add(admin.Session.PutAsync($"/api/admin/roles/{role["id"]}", new
        {
            name = "Nhân sự – Tiền lương", description = (string?)role["description"],
            permissions = Json.Strings(role["permissions"]).ToArray(), concurrencyStamp = (string?)role["concurrencyStamp"],
        }));
        var responses = await Task.WhenAll(requests);

        // Chỉ cấm lỗi máy chủ (deadlock, hết giờ chờ khoá). 409 hợp lệ: sửa tài khoản có thể gặp concurrencyStamp vừa đổi.
        foreach (var r in responses)
            Assert.True((int)r.StatusCode < 500,
                $"{r.RequestMessage?.Method} {r.RequestMessage?.RequestUri}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        foreach (var r in responses) r.Dispose();
        foreach (var name in new[] { Demo.Bgd, Demo.KhaiThac, Demo.KyThuat, Demo.TaiChinh, Demo.NhanSu })
            Assert.Equal("disabled", (string?)(await admin.UserAsync(name))["status"]);
    }

    [Fact]
    public async Task Last_two_admins_disabling_each_other_at_once_leave_exactly_one_active()
    {
        await using var factory = new DvpApiFactory();
        var adminA = await AdminApi.LoginAsync(factory);
        using var _ = adminA.Session;
        var (bId, temporary, _) = await adminA.CreateUserAsync("quan.tri.song", null, Demo.SystemRole);
        var (bSession, _) = await AdminApi.ActivateAsync(factory, "quan.tri.song", temporary);
        using var __ = bSession;
        var aId = await new AdminApi(bSession).UserIdAsync(Demo.Admin);

        var responses = await Task.WhenAll(
            adminA.Session.PostAsync($"/api/admin/users/{bId}/disable"),
            bSession.PostAsync($"/api/admin/users/{aId}/disable"));

        // Bên thua nhận 409 last_admin nếu đã qua bước kiểm phiên; nếu request của nó tới sau khi bên thắng commit thì phiên
        // của nó đã bị khoá: 401 disabled. Cả hai đều đúng; điều không được xảy ra là cả hai cùng 204.
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        var loser = responses.Single(r => r.StatusCode != HttpStatusCode.NoContent);
        if (loser.StatusCode == HttpStatusCode.Conflict) await Expect.Problem(loser, HttpStatusCode.Conflict, "last_admin");
        else await Expect.Problem(loser, HttpStatusCode.Unauthorized, "disabled");
        var aWon = responses[0].StatusCode == HttpStatusCode.NoContent;
        var checker = new AdminApi(aWon ? adminA.Session : bSession);
        Assert.Equal(aWon ? "disabled" : "active", (string?)(await checker.UserAsync("quan.tri.song"))["status"]);
        Assert.Equal(aWon ? "active" : "disabled", (string?)(await checker.UserAsync(Demo.Admin))["status"]);
        foreach (var r in responses) r.Dispose();
    }
}
