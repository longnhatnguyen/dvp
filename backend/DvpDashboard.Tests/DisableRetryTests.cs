using System.Data.Common;
using System.Net;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Khoá tài khoản (DisableUserCommand) chạy xen với một request khác đúng ở kẽ hở giữa lúc handler đọc tài khoản và lúc
/// lấy khoá quản trị (AdminWriteLock). Kẽ hở được mở tất định: interceptor dừng handler ngay trước sp_getapplock, chạy trọn request kia
/// trên DB thật, rồi cho handler đi tiếp. Test đua ngẫu nhiên (DisabledSessionTests) hiếm khi trúng kẽ hở này.
/// </summary>
public sealed class DisableRetryTests
{
    [Fact]
    public async Task Disable_retries_when_user_changes_password_between_read_and_write()
    {
        var gate = new SerializableTransactionGate();
        await using var factory = new GatedApiFactory(gate);
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (id, temporary, _) = await admin.CreateUserAsync("khoa.dua", null, "Khai thác");
        using var user = new ApiSession(factory);
        await user.LoginAsync("khoa.dua", temporary);

        // Người bị khoá đổi mật khẩu 2 lần liền, mỗi lần đúng trước lúc handler mở transaction: lần ghi của handler
        // gặp ConcurrencyFailure ở cả lượt 1 và lượt 2.
        var password = temporary;
        var changes = new List<HttpStatusCode>();
        gate.Hook = async call =>
        {
            if (call > 2) return;
            var next = Secrets.NewPassword();
            using var change = await user.PostAsync("/api/auth/change-password", new { currentPassword = password, newPassword = next });
            changes.Add(change.StatusCode);
            password = next;
        };

        using var disable = await admin.Session.PostAsync($"/api/admin/users/{id}/disable");
        gate.Hook = null;

        // Contract mục 6: disable chỉ có 204. Admin không phải bấm lại vì người kia vừa đổi mật khẩu.
        await Expect.Status(disable, HttpStatusCode.NoContent);
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent], changes);
        Assert.Equal("disabled", (string?)(await admin.UserAsync("khoa.dua"))["status"]);
        using var after = await user.GetAsync("/api/auth/me");
        await Expect.SessionRejected(after);
    }

    [Fact]
    public async Task Disable_under_endless_contention_gives_up_with_conflict_and_no_audit()
    {
        var gate = new SerializableTransactionGate();
        await using var factory = new GatedApiFactory(gate);
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (id, temporary, _) = await admin.CreateUserAsync("khoa.tranh", null, "Khai thác");
        using var user = new ApiSession(factory);
        await user.LoginAsync("khoa.tranh", temporary);

        // Lần nào handler sắp ghi cũng có người ghi chen trước. Chặn trên 10 lượt để bản lỗi (thử lại vô hạn) không treo test:
        // quá 10 lượt thì ngừng chen, handler sẽ thành công và test đỏ vì mong đợi 409.
        var password = temporary;
        gate.Hook = async call =>
        {
            if (call > 10) return;
            var next = Secrets.NewPassword();
            using var change = await user.PostAsync("/api/auth/change-password", new { currentPassword = password, newPassword = next });
            await Expect.Status(change, HttpStatusCode.NoContent);
            password = next;
        };

        using var disable = await admin.Session.PostAsync($"/api/admin/users/{id}/disable");
        gate.Hook = null;

        await Expect.Problem(disable, HttpStatusCode.Conflict, "concurrency_conflict");
        Assert.InRange(gate.Calls, 2, 10);
        Assert.Equal("active", (string?)(await admin.UserAsync("khoa.tranh"))["status"]);
        var audit = Json.Objects((await admin.Session.GetObjectAsync("/api/admin/audit?action=user.disable&pageSize=100"))["items"]);
        Assert.DoesNotContain(audit, e => ((string?)e["detail"])?.Contains("khoa.tranh", StringComparison.Ordinal) == true);
    }

    /// <summary>
    /// Nhánh last_admin của disable: hai admin hệ thống khoá lẫn nhau. Admin A đã đọc B và qua bước kiểm "không tự khoá";
    /// ngay trước transaction của A, B khoá A xong. Trong transaction, A thấy B là admin hoạt động cuối cùng: 409 last_admin,
    /// B vẫn hoạt động, nhật ký chỉ có lần khoá của B, không có dòng nào cho thao tác thất bại của A.
    /// </summary>
    [Fact]
    public async Task Mutual_disable_of_last_two_admins_rejects_second_without_audit()
    {
        var gate = new SerializableTransactionGate();
        await using var factory = new GatedApiFactory(gate);
        var adminA = await AdminApi.LoginAsync(factory);
        using var _ = adminA.Session;
        var (bId, temporary, _) = await adminA.CreateUserAsync("quan.tri.b", null, Demo.SystemRole);
        var (bSession, _) = await AdminApi.ActivateAsync(factory, "quan.tri.b", temporary);
        using var __ = bSession;
        var adminB = new AdminApi(bSession);
        var aId = await adminB.UserIdAsync(Demo.Admin);

        HttpStatusCode? bDisablesA = null;
        gate.Hook = async call =>
        {
            if (call != 1) return; // lượt 2 là transaction của chính request B bên dưới
            using var response = await bSession.PostAsync($"/api/admin/users/{aId}/disable");
            bDisablesA = response.StatusCode;
        };

        using var aDisablesB = await adminA.Session.PostAsync($"/api/admin/users/{bId}/disable");
        gate.Hook = null;

        Assert.Equal(HttpStatusCode.NoContent, bDisablesA);
        await Expect.Problem(aDisablesB, HttpStatusCode.Conflict, "last_admin");
        Assert.Equal("active", (string?)(await adminB.UserAsync("quan.tri.b"))["status"]);
        Assert.Equal("disabled", (string?)(await adminB.UserAsync(Demo.Admin))["status"]);
        var disables = Json.Objects((await bSession.GetObjectAsync("/api/admin/audit?action=user.disable&pageSize=100"))["items"]).ToList();
        var line = Assert.Single(disables);
        Assert.Equal("quan.tri.b", (string?)line["userName"]);
    }

    /// <summary>API thật trên DB thật, thêm interceptor cho AuthDbContext.</summary>
    private sealed class GatedApiFactory(SerializableTransactionGate gate) : DvpApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton<IDbContextOptionsConfiguration<AuthDbContext>>(
                new AddGate(gate)));
        }
    }

    /// <summary>Gắn interceptor vào options mà AddDbContext của API dựng cho AuthDbContext.</summary>
    private sealed class AddGate(SerializableTransactionGate gate) : IDbContextOptionsConfiguration<AuthDbContext>
    {
        public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder) => optionsBuilder.AddInterceptors(gate);
    }

    /// <summary>
    /// Trước mỗi lệnh lấy khoá quản trị (<see cref="AdminWriteLock"/>), khi đã gắn Hook, chờ Hook chạy xong rồi mới cho lệnh chạy.
    /// Hook nhận số thứ tự lượt gọi (từ 1). Lúc này handler chưa giữ khoá và chưa đọc gì trong transaction, nên request khác ghi được.
    /// </summary>
    private sealed class SerializableTransactionGate : DbCommandInterceptor
    {
        private int _calls;

        public Func<int, Task>? Hook { get; set; }

        public int Calls => Volatile.Read(ref _calls);

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains(AdminWriteLock.Resource, StringComparison.Ordinal) && Hook is { } hook)
                await hook(Interlocked.Increment(ref _calls));
            return result;
        }
    }
}
