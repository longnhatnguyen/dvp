using DvpDashboard.Api.Modules.Identity.Admin;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Me;

namespace DvpDashboard.Api.Modules.Identity;

/// <summary>
/// Tài khoản, đăng nhập, phân quyền, khoá API, quản trị (người dùng, vai trò, nhóm, phòng ban, nhật ký) và dữ liệu cá nhân (/me).
/// Sở hữu schema <c>auth</c> (<see cref="AuthDbContext"/>). Module khác chỉ dùng <c>Identity.Public</c>.
/// </summary>
public static class IdentityModule
{
    /// <summary>Identity + cookie, SQL Server, Data Protection, XSRF, giới hạn tần suất đăng nhập, mặc định mọi endpoint cần đăng nhập.</summary>
    public static WebApplicationBuilder AddIdentityModule(this WebApplicationBuilder builder) => builder.AddDvpAuth();

    /// <summary>Middleware xác thực và phân quyền. Gọi đúng 1 lần, sau middleware chung, trước khi map endpoint; thứ tự bên trong không được đổi.</summary>
    public static WebApplication UseIdentityModule(this WebApplication app)
    {
        // Xác thực trước giới hạn tần suất: hạn mức dashboard tính theo người dùng nên cần http.User.
        app.UseAuthentication();
        app.UseRateLimiter();
        // Khoá API sai: nhật ký + 401 api_key_invalid ở mọi endpoint (contract v1.18 mục 19). Sau rate limiter để dò khoá nhận 429 trước.
        app.UseMiddleware<ApiKeyGateMiddleware>();
        // Kiểm phiên với DB: tài khoản bị khoá hoặc đã đăng xuất mất phiên ngay ở request kế tiếp.
        app.UseMiddleware<SessionGuardMiddleware>();
        app.UseAuthorization();
        // Hai middleware dưới đặt sau UseAuthorization: phiên hết hạn phải trả 401, không phải 403 hay 400.
        app.UseMiddleware<MustChangePasswordMiddleware>();
        app.UseMiddleware<XsrfMiddleware>();
        return app;
    }

    public static RouteGroupBuilder MapIdentityEndpoints(this RouteGroupBuilder api)
    {
        api.MapAuthEndpoints();
        api.MapAdminEndpoints();
        // Bộ lọc đã lưu và yêu thích của chính người đăng nhập (contract v1.15 mục 17).
        api.MapMeEndpoints();
        return api;
    }

    /// <summary>Tạo/nâng cấp DB tài khoản rồi seed. Ngoài Development mà chưa có tài khoản và thiếu Seed__AdminPassword thì dừng ở đây.</summary>
    public static Task InitializeIdentityAsync(this WebApplication app) => AuthSeeder.InitializeAsync(app);
}
