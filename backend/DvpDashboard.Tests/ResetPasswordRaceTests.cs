using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// N-a: lần kiểm lại "tài khoản đích có admin:*" trong transaction của reset-password (UserAdmin.ResetPassword). Filter
/// GuardPrivilegedTarget chạy trước transaction; nếu admin hệ thống cấp admin:* đúng lúc đó mà reset không kiểm lại, trợ lý
/// (chỉ có admin:users) cầm mật khẩu tạm của một tài khoản quản trị. Hai lệnh chạy song song qua barrier, nhiều vòng:
/// không vòng nào được cả hai cùng thành công.
/// </summary>
public sealed class ResetPasswordRaceTests
{
    private const int Rounds = 60;
    private const string AuditRole = "Kiểm soát nhật ký";
    private const string BaseRole = "Khai thác";

    [Fact]
    public async Task Assistant_reset_racing_admin_grant_never_both_succeed()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(AuditRole, "admin:audit");
        await admin.CreateRoleAsync("Trợ lý tài khoản", "admin:users");
        var (_, assistantTemp, _) = await admin.CreateUserAsync("tro.ly", null, "Trợ lý tài khoản");
        var (assistant, _) = await AdminApi.ActivateAsync(factory, "tro.ly", assistantTemp);
        using var __ = assistant;
        string[] grantRoleIds = [await admin.RoleIdAsync(BaseRole), await admin.RoleIdAsync(AuditRole)];

        var outcomes = new Dictionary<(HttpStatusCode Reset, HttpStatusCode Grant), int>();
        for (var round = 0; round < Rounds; round++)
        {
            // Tài khoản do admin hệ thống tạo: một mình lệnh cấp quyền thành công, một mình lệnh reset của trợ lý cũng thành công.
            var userName = $"dua.{round}";
            await admin.CreateUserAsync(userName, null, BaseRole);
            var target = await admin.UserAsync(userName);
            var id = (string)target["id"]!;
            var grantBody = new
            {
                fullName = (string?)target["fullName"], departmentCode = (string?)null, roleIds = grantRoleIds,
                concurrencyStamp = (string?)target["concurrencyStamp"],
            };

            using var barrier = new Barrier(2);
            var reset = Task.Run(async () =>
            {
                barrier.SignalAndWait();
                return await assistant.PostAsync($"/api/admin/users/{id}/reset-password");
            });
            var grant = Task.Run(async () =>
            {
                barrier.SignalAndWait();
                return await admin.Session.PutAsync($"/api/admin/users/{id}", grantBody);
            });
            using var resetResponse = await reset;
            using var grantResponse = await grant;

            var key = (resetResponse.StatusCode, grantResponse.StatusCode);
            outcomes[key] = outcomes.GetValueOrDefault(key) + 1;
            Assert.False(key is (HttpStatusCode.OK, HttpStatusCode.OK),
                $"Vòng {round}: trợ lý nhận mật khẩu tạm và tài khoản được cấp admin:audit cùng lúc.");
            // Thua cuộc phải là một trong các lỗi đã biết, không phải 500.
            Assert.Contains(resetResponse.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Forbidden });
            Assert.Contains(grantResponse.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        }

        // Cả hai thứ tự đều phải xảy ra ít nhất một lần, không thì test không đo được gì.
        Assert.True(outcomes.Keys.Any(k => k.Reset == HttpStatusCode.OK) && outcomes.Keys.Any(k => k.Grant == HttpStatusCode.OK),
            "Phân bố kết quả: " + string.Join(", ", outcomes.Select(o => $"{(int)o.Key.Reset}/{(int)o.Key.Grant}×{o.Value}")));
    }
}
