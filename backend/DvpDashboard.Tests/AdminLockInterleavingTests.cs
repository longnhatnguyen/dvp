using System.Data.Common;
using System.Diagnostics;
using System.Net;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Khoá quản trị (<see cref="AdminWriteLock"/>) phải bao trọn đoạn "kiểm rồi ghi" của từng lệnh. Mỗi test dừng lệnh thứ nhất
/// ngay trước câu ghi đầu tiên của nó (đã qua mọi bước kiểm trong transaction), cho lệnh thứ hai chạy tới khi xong hoặc bị
/// SQL Server bắt chờ khoá, rồi mới thả lệnh thứ nhất. Có khoá: lệnh thứ hai chờ, kiểm sau khi lệnh thứ nhất commit và bị từ
/// chối. Thiếu khoá (transaction thường): cả hai cùng qua kiểm tra và cùng ghi, bất biến bị vi phạm. Thứ tự chen là tất định,
/// không dựa vào đua ngẫu nhiên.
/// </summary>
public sealed class AdminLockInterleavingTests
{
    private const string BaseRole = "Khai thác";
    private const string RoleR = "Vai trò R";
    private const string DataCode = "container.tp_mix.view";

    /// <summary>
    /// I1-bis, UpdateRole ↔ UpdateUser: sửa vai trò R thêm admin:audit đã kiểm "không tài khoản nào có mật khẩu do trợ lý cấp
    /// giữ R"; cùng lúc gán R cho đúng một tài khoản như vậy, đã kiểm "R chưa có admin:*". Chỉ một bên được thành công.
    /// </summary>
    [Fact]
    public async Task Granting_admin_to_role_and_assigning_it_to_flagged_account_cannot_both_pass()
    {
        var gate = new FirstWriteGate();
        await using var factory = new GatedApiFactory(gate);
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(RoleR, DataCode);
        var assistant = await AssistantAsync(factory, admin);
        using var __ = assistant.Session;
        // Trợ lý tạo tài khoản: mật khẩu do người không giữ vai trò hệ thống cấp.
        await assistant.CreateUserAsync("dich.r", null, BaseRole);

        var role = await admin.RoleAsync(RoleR);
        var target = await admin.UserAsync("dich.r");
        var roleBody = new
        {
            name = RoleR, description = (string?)role["description"],
            permissions = new[] { DataCode, Permissions.AdminAudit }, concurrencyStamp = (string?)role["concurrencyStamp"],
        };
        var userBody = new
        {
            fullName = (string?)target["fullName"], departmentCode = (string?)null,
            roleIds = new[] { await admin.RoleIdAsync(BaseRole), (string)role["id"]! }, concurrencyStamp = (string?)target["concurrencyStamp"],
        };

        Task<HttpResponseMessage>? assign = null;
        gate.Arm("UPDATE [auth].[AspNetRoles]", async () =>
            assign = await RunUntilDoneOrBlockedAsync(factory, () => admin.Session.PutAsync($"/api/admin/users/{target["id"]}", userBody)));

        using var grant = await admin.Session.PutAsync($"/api/admin/roles/{role["id"]}", roleBody);
        Assert.True(gate.Fired, "Gate không dừng được lệnh sửa vai trò trước câu ghi.");
        using var assigned = await assign!;

        await Expect.Status(grant, HttpStatusCode.OK);
        await Expect.Problem(assigned, HttpStatusCode.Conflict, "temporary_password");
        Assert.Equal([BaseRole], await RoleNamesAsync(admin, "dich.r"));
    }

    /// <summary>
    /// DeleteRole ↔ UpdateUser: xoá vai trò R đã kiểm "không tài khoản nào giữ R"; cùng lúc gán R cho một tài khoản, đã kiểm "R
    /// còn tồn tại". Không được để lệnh gán báo thành công rồi vai trò bị xoá (cascade gỡ âm thầm khỏi tài khoản, nhật ký ghi
    /// "đã gán" cho một vai trò không còn).
    /// </summary>
    [Fact]
    public async Task Deleting_role_while_it_is_being_assigned_rejects_the_assignment()
    {
        var gate = new FirstWriteGate();
        await using var factory = new GatedApiFactory(gate);
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(RoleR, DataCode);
        await admin.CreateUserAsync("gan.r", null, BaseRole);

        var roleId = await admin.RoleIdAsync(RoleR);
        var target = await admin.UserAsync("gan.r");
        var userBody = new
        {
            fullName = (string?)target["fullName"], departmentCode = (string?)null,
            roleIds = new[] { await admin.RoleIdAsync(BaseRole), roleId }, concurrencyStamp = (string?)target["concurrencyStamp"],
        };

        Task<HttpResponseMessage>? assign = null;
        gate.Arm("DELETE FROM [auth].[AspNetRoles]", async () =>
            assign = await RunUntilDoneOrBlockedAsync(factory, () => admin.Session.PutAsync($"/api/admin/users/{target["id"]}", userBody)));

        using var delete = await admin.Session.DeleteAsync($"/api/admin/roles/{roleId}");
        Assert.True(gate.Fired, "Gate không dừng được lệnh xoá vai trò trước câu ghi.");
        using var assigned = await assign!;

        await Expect.Status(delete, HttpStatusCode.NoContent);
        await Expect.ValidationError(assigned, "roleIds");
        Assert.Equal([BaseRole], await RoleNamesAsync(admin, "gan.r"));
        var updates = Json.Objects((await admin.Session.GetObjectAsync("/api/admin/audit?action=user.update&pageSize=100"))["items"]);
        Assert.DoesNotContain(updates, e => ((string?)e["detail"])?.Contains("gan.r", StringComparison.Ordinal) == true);
    }

    /// <summary>
    /// I1-bis, CreateUser ↔ UpdateRole: trợ lý (chỉ admin:users) tạo tài khoản với vai trò R, đã kiểm "R chưa có admin:*";
    /// cùng lúc admin hệ thống thêm admin:audit vào R, đã kiểm "không tài khoản nào có mật khẩu do trợ lý cấp giữ R".
    /// Không được kết thúc với một tài khoản mà trợ lý biết mật khẩu đang giữ vai trò có quyền quản trị.
    /// </summary>
    [Fact]
    public async Task Creating_account_with_role_while_role_gains_admin_cannot_both_pass()
    {
        var gate = new FirstWriteGate();
        await using var factory = new GatedApiFactory(gate);
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        await admin.CreateRoleAsync(RoleR, DataCode);
        var assistant = await AssistantAsync(factory, admin);
        using var __ = assistant.Session;

        var role = await admin.RoleAsync(RoleR);
        var roleBody = new
        {
            name = RoleR, description = (string?)role["description"],
            permissions = new[] { DataCode, Permissions.AdminAudit }, concurrencyStamp = (string?)role["concurrencyStamp"],
        };
        var createBody = new { userName = "moi.r", fullName = "Người thử moi.r", departmentCode = (string?)null, roleIds = new[] { (string)role["id"]! } };

        Task<HttpResponseMessage>? grant = null;
        gate.Arm("INSERT INTO [auth].[AspNetUsers]", async () =>
            grant = await RunUntilDoneOrBlockedAsync(factory, () => admin.Session.PutAsync($"/api/admin/roles/{role["id"]}", roleBody)));

        using var create = await assistant.Session.PostAsync("/api/admin/users", createBody);
        Assert.True(gate.Fired, "Gate không dừng được lệnh tạo tài khoản trước câu ghi.");
        using var granted = await grant!;

        await Expect.Status(create, HttpStatusCode.Created);
        await Expect.Problem(granted, HttpStatusCode.Conflict, "temporary_password");
        Assert.Equal([DataCode], Json.Strings((await admin.RoleAsync(RoleR))["permissions"]).ToArray());
    }

    /// <summary>
    /// Nghi vấn deadlock 1205 giữa lần ghi AspNetUsers của Identity (đăng nhập ghi LastLoginAt, đăng xuất đổi security stamp)
    /// và transaction quản trị READ COMMITTED đang giữ khoá dòng của cùng tài khoản. Trộn nhiều vòng đăng nhập/đăng xuất với
    /// sửa, khoá/mở khoá, đặt lại mật khẩu, sửa vai trò trên đúng các tài khoản đó: không request nào được 5xx.
    /// Đây là test đua (không tất định): xanh là bằng chứng phủ định có giới hạn, không phải chứng minh.
    /// </summary>
    [Fact]
    public async Task Logins_and_logouts_mixed_with_admin_writes_never_fail_with_server_error()
    {
        const int rounds = 15;
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        string[] loginUsers = [Demo.Bgd, Demo.KhaiThac, Demo.KyThuat, Demo.TaiChinh];
        var failures = new List<string>();
        var statuses = new Dictionary<string, int>();

        for (var round = 0; round < rounds; round++)
        {
            // Đọc trước body cho các lệnh ghi để chỉ phần ghi chạy song song.
            var bodies = new List<(string Url, object Body)>();
            foreach (var name in loginUsers)
            {
                var u = await admin.UserAsync(name);
                bodies.Add(($"/api/admin/users/{u["id"]}", new
                {
                    fullName = $"Người dùng {name} v{round}", departmentCode = (string?)u["department"]?["code"],
                    roleIds = Json.Objects(u["roles"]).Select(r => (string)r["id"]!).ToArray(), concurrencyStamp = (string?)u["concurrencyStamp"],
                }));
            }
            var role = await admin.RoleAsync("Ban Giám đốc");
            var nhanSuId = await admin.UserIdAsync(Demo.NhanSu);
            var bgdId = await admin.UserIdAsync(Demo.Bgd);

            var tasks = new List<Task<(string Label, HttpStatusCode Status, string Body)>>();
            foreach (var name in loginUsers)
                for (var copy = 0; copy < 2; copy++)
                    tasks.Add(LoginLogoutAsync(factory, name, factory.DemoPassword));
            foreach (var (url, body) in bodies)
                tasks.Add(Describe("PUT user", admin.Session.PutAsync(url, body)));
            tasks.Add(Describe("PUT role", admin.Session.PutAsync($"/api/admin/roles/{role["id"]}", new
            {
                name = "Ban Giám đốc", description = $"Mô tả v{round}",
                permissions = Json.Strings(role["permissions"]).ToArray(), concurrencyStamp = (string?)role["concurrencyStamp"],
            })));
            tasks.Add(Describe("reset nhansu", admin.Session.PostAsync($"/api/admin/users/{nhanSuId}/reset-password")));
            tasks.Add(DisableEnableAsync(admin.Session, bgdId));

            foreach (var (label, status, body) in await Task.WhenAll(tasks))
            {
                var key = $"{label} {(int)status}";
                statuses[key] = statuses.GetValueOrDefault(key) + 1;
                if ((int)status >= 500) failures.Add($"vòng {round}: {key} {body}");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures)
            + Environment.NewLine + "Phân bố: " + string.Join(", ", statuses.Select(s => $"{s.Key}×{s.Value}")));
        // Phải có ghi thật xảy ra, không thì test không đo được gì.
        Assert.Contains(statuses.Keys, k => k == "logout 204");
        Assert.Contains(statuses.Keys, k => k == "PUT user 200");
    }

    private static async Task<(string, HttpStatusCode, string)> Describe(string label, Task<HttpResponseMessage> request)
    {
        using var response = await request;
        return (label, response.StatusCode, (int)response.StatusCode >= 500 ? await response.Content.ReadAsStringAsync() : "");
    }

    /// <summary>Đăng nhập, gọi me lấy XSRF, đăng xuất. Trả về lỗi đầu tiên gặp, hoặc logout nếu trọn vẹn.</summary>
    private static async Task<(string, HttpStatusCode, string)> LoginLogoutAsync(DvpApiFactory factory, string userName, string password)
    {
        using var session = new ApiSession(factory);
        var login = await Describe("login", session.PostLoginAsync(userName, password));
        // 401 disabled hợp lệ khi bgd đang bị khoá tạm trong vòng này.
        if (login.Item2 != HttpStatusCode.OK) return login;
        var me = await Describe("me", session.GetAsync("/api/auth/me"));
        if (me.Item2 != HttpStatusCode.OK) return me;
        return await Describe("logout", session.PostAsync("/api/auth/logout"));
    }

    private static async Task<(string, HttpStatusCode, string)> DisableEnableAsync(ApiSession admin, string id)
    {
        var disable = await Describe("disable bgd", admin.PostAsync($"/api/admin/users/{id}/disable"));
        if ((int)disable.Item2 >= 500) return disable;
        return await Describe("enable bgd", admin.PostAsync($"/api/admin/users/{id}/enable"));
    }

    private static async Task<AdminApi> AssistantAsync(DvpApiFactory factory, AdminApi admin)
    {
        await admin.CreateRoleAsync("Trợ lý tài khoản", Permissions.AdminUsers);
        var (_, temporary, _) = await admin.CreateUserAsync("tro.ly", null, "Trợ lý tài khoản");
        var (session, _) = await AdminApi.ActivateAsync(factory, "tro.ly", temporary);
        return new AdminApi(session);
    }

    private static async Task<string[]> RoleNamesAsync(AdminApi admin, string userName) =>
        Json.Objects((await admin.UserAsync(userName))["roles"]).Select(r => (string)r["name"]!).Order(StringComparer.Ordinal).ToArray();

    /// <summary>
    /// Chạy request thứ hai cho tới khi nó xong, hoặc khi SQL Server bắt nó chờ khoá (dòng WAIT trong sys.dm_tran_locks của DB
    /// test, kể cả khoá ứng dụng của sp_getapplock). Không đoán bằng thời gian: chỉ trả về khi một trong hai điều đó đã xảy ra.
    /// </summary>
    private static async Task<Task<HttpResponseMessage>> RunUntilDoneOrBlockedAsync(DvpApiFactory factory, Func<Task<HttpResponseMessage>> request)
    {
        var task = Task.Run(request);
        await using var connection = new SqlConnection(TestDatabase.ConnectionString(factory.DatabaseName));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sys.dm_tran_locks WHERE resource_database_id = DB_ID() AND request_status = 'WAIT'";
        var clock = Stopwatch.StartNew();
        while (!task.IsCompleted)
        {
            if ((int)(await command.ExecuteScalarAsync())! > 0) return task;
            if (clock.Elapsed > TimeSpan.FromSeconds(15))
                throw new TimeoutException("Request thứ hai không xong cũng không chờ khoá sau 15 giây.");
            await Task.Delay(10);
        }
        return task;
    }

    /// <summary>API thật trên DB thật, thêm interceptor cho AuthDbContext.</summary>
    private sealed class GatedApiFactory(FirstWriteGate gate) : DvpApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton<IDbContextOptionsConfiguration<AuthDbContext>>(new AddGate(gate)));
        }
    }

    private sealed class AddGate(FirstWriteGate gate) : IDbContextOptionsConfiguration<AuthDbContext>
    {
        public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder) => optionsBuilder.AddInterceptors(gate);
    }

    /// <summary>
    /// Một lần duy nhất: lệnh SQL đầu tiên chứa đoạn đã đăng ký (câu ghi đầu tiên của handler cần dừng) chờ hook chạy xong rồi
    /// mới được gửi đi. Lúc đó handler đã qua mọi bước kiểm trong transaction và, nếu có khoá quản trị, đang giữ nó.
    /// </summary>
    private sealed class FirstWriteGate : DbCommandInterceptor
    {
        private string? _fragment;
        private Func<Task>? _hook;
        private int _fired;

        public bool Fired => Volatile.Read(ref _fired) == 1;

        public void Arm(string fragment, Func<Task> hook)
        {
            _fragment = fragment;
            Volatile.Write(ref _hook, hook);
        }

        private async Task PassAsync(DbCommand command)
        {
            if (Volatile.Read(ref _hook) is null || _fragment is null
                || !command.CommandText.Contains(_fragment, StringComparison.Ordinal)) return;
            if (Interlocked.Exchange(ref _hook, null) is not { } hook) return;
            Volatile.Write(ref _fired, 1);
            await hook();
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            await PassAsync(command);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await PassAsync(command);
            return result;
        }
    }
}
