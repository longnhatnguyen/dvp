using System.Security.Claims;
using System.Text.Json;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>Đăng nhập, đăng xuất, thông tin phiên, đổi mật khẩu (contract mục 5).</summary>
public static class AuthEndpoints
{
    private static readonly AppUser DummyUser = new();
    private static string? _dummyHash;

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapPost("/login", Login)
            .AllowAnonymous()
            .RequireRateLimiting(AuthSetup.LoginRateLimitPolicy)
            .WithMetadata(SkipXsrfCheck.Instance, AllowDuringPasswordChange.Instance);
        auth.MapPost("/logout", Logout).WithMetadata(AllowDuringPasswordChange.Instance);
        auth.MapGet("/me", Me).WithMetadata(AllowDuringPasswordChange.Instance);
        auth.MapPost("/change-password", ChangePassword).WithMetadata(AllowDuringPasswordChange.Instance);
        return auth;
    }

    /// <summary>
    /// Quyền, vai trò, phòng đọc từ claims (làm mới ≤ 1 phút); chức vụ và tên nhóm (v1.16) đọc từ DB theo id trong phiên,
    /// vì không mang quyền và không cần nằm trong cookie.
    /// </summary>
    public static async Task<MeDto> BuildMeAsync(ClaimsPrincipal user, DepartmentCatalog data, AuthDbContext db, CancellationToken ct)
    {
        var scope = AccessScope.From(user);
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var position = await (from u in db.Users
                              join p in db.Positions on u.PositionCode equals p.Code
                              where u.Id == userId
                              select new PositionRefDto(p.Code, p.Name)).FirstOrDefaultAsync(ct);
        var groups = await (from m in db.GroupMembers
                            join g in db.Groups on m.GroupId equals g.Id
                            where m.UserId == userId
                            select g.Name).ToListAsync(ct);
        return new MeDto(
            user.Identity?.Name ?? "",
            user.FindFirst(AppClaims.FullName)?.Value ?? "",
            DepartmentOf(scope.DepartmentCode, data),
            user.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().Order(StringComparer.Ordinal).ToList(),
            user.FindFirst(AppClaims.MustChangePassword)?.Value == "true",
            scope.Tabs,
            scope.WorkforceScopeName,
            scope.Admin,
            scope.Has(Permissions.DataSync),
            scope.Permissions,
            scope.Modules,
            position,
            groups.Order(StringComparer.Ordinal).ToList());
    }

    public static DepartmentDto? DepartmentOf(string? code, DepartmentCatalog data) =>
        code is null ? null : new DepartmentDto(code, data.Departments.FirstOrDefault(d => d.Code == code)?.Name ?? code);

    private static async Task<IResult> Login(HttpContext http, UserManager<AppUser> users,
        SignInManager<AppUser> signIn, AuditLog audit, DepartmentCatalog data, AccountLocks locks, AuthDbContext db, SecuritySettingsStore settings)
    {
        // Chỉ nhận JSON: form của trang khác không gửi được vào đây (login không kiểm XSRF).
        var (body, bodyError) = await ReadJsonAsync<LoginRequest>(http);
        if (bodyError is not null) return bodyError;

        var userName = body?.UserName?.Trim() ?? "";
        var password = body?.Password ?? "";
        var errors = new Dictionary<string, string[]>();
        if (userName.Length == 0) errors["userName"] = ["Nhập tên đăng nhập."];
        if (password.Length == 0) errors["password"] = ["Nhập mật khẩu."];
        if (errors.Count > 0) return ApiProblem.Validation(errors);

        var user = await users.FindByNameAsync(userName);
        if (user is null)
        {
            // Vẫn băm 1 lần để thời gian phản hồi không cho biết tên đăng nhập nào có thật.
            _dummyHash ??= users.PasswordHasher.HashPassword(DummyUser, PasswordGenerator.Generate());
            _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, _dummyHash, password);
            await audit.WriteAsync(http, "login.failure", userName, "Tên đăng nhập không tồn tại.");
            return InvalidCredentials();
        }

        // Mỗi lần sai phải được đếm: tuần tự hoá theo tài khoản và đọc lại bộ đếm mới nhất trước khi kiểm.
        using var accountLock = await locks.AcquireAsync(user.Id, http.RequestAborted);
        await db.Entry(user).ReloadAsync(http.RequestAborted);
        var wasLockedOut = await users.IsLockedOutAsync(user);
        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            var current = await settings.GetAsync(http.RequestAborted);
            await audit.WriteAsync(http, wasLockedOut ? "login.failure" : "login.locked", user.UserName, wasLockedOut
                ? "Đăng nhập khi tài khoản đang bị tạm khoá."
                : $"Nhập sai mật khẩu {current.LockoutAttempts} lần liên tiếp, tài khoản bị tạm khoá {current.LockoutMinutes} phút.");
            return LockedOut(await users.GetLockoutEndDateAsync(user));
        }
        if (!result.Succeeded)
        {
            await audit.WriteAsync(http, "login.failure", user.UserName, "Sai mật khẩu.");
            return InvalidCredentials();
        }
        // Chỉ báo "đã bị khoá" khi mật khẩu đúng, để người đoán mật khẩu không biết được trạng thái tài khoản.
        if (user.IsDisabled)
        {
            await audit.WriteAsync(http, "login.failure", user.UserName, "Tài khoản đã bị khoá.");
            return ApiProblem.Of(StatusCodes.Status401Unauthorized, "disabled", "Tài khoản đã bị khoá. Liên hệ quản trị hệ thống.");
        }

        // Cookie phiên không "ghi nhớ đăng nhập". SignInAsync gán luôn principal mới vào http.User.
        await signIn.SignInAsync(user, isPersistent: false);
        user.LastLoginAt = DateTime.UtcNow;
        await users.UpdateAsync(user); // Lỗi ghi giờ đăng nhập (sửa đồng thời) không làm hỏng lần đăng nhập.
        await audit.WriteAsync(http, "login.success", user.UserName, "Đăng nhập thành công.");
        return Results.Ok(await BuildMeAsync(http.User, data, db, http.RequestAborted));
    }

    private static async Task<IResult> Logout(HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn, AuditLog audit)
    {
        var userName = AuditLog.Actor(http);
        // Thu hồi ở server: bản sao cookie (kể cả phiên ở máy khác của cùng người) hết hiệu lực ở lần kiểm security stamp kế tiếp (≤ 1 phút).
        if (await users.GetUserAsync(http.User) is { } user)
            await users.UpdateSecurityStampAsync(user);
        await signIn.SignOutAsync();
        http.Response.Cookies.Delete(AuthSetup.XsrfCookie, new CookieOptions { Path = "/" });
        await audit.WriteAsync(http, "logout", userName, "Đăng xuất.");
        return Results.NoContent();
    }

    private static async Task<IResult> Me(HttpContext http, IAntiforgery antiforgery, DepartmentCatalog data, IHostEnvironment env, AuthDbContext db)
    {
        // Antiforgery tự ghi Cache-Control "no-cache, no-store" (vẫn có no-store). Đặt sẵn giá trị đó để nó không log cảnh báo ghi đè.
        http.Response.Headers.CacheControl = "no-cache, no-store";
        var tokens = antiforgery.GetAndStoreTokens(http);
        http.Response.Cookies.Append(AuthSetup.XsrfCookie, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false, // Angular HttpClient đọc cookie này rồi gửi lại trong header X-XSRF-TOKEN.
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Secure = !env.IsDevelopment() || http.Request.IsHttps,
        });
        return Results.Ok(await BuildMeAsync(http.User, data, db, http.RequestAborted));
    }

    private static async Task<IResult> ChangePassword(HttpContext http, UserManager<AppUser> users,
        SignInManager<AppUser> signIn, AuditLog audit, AccountLocks locks, AuthDbContext db, SecuritySettingsStore settings)
    {
        var (body, bodyError) = await ReadJsonAsync<ChangePasswordRequest>(http);
        if (bodyError is not null) return bodyError;

        var current = body?.CurrentPassword ?? "";
        var next = body?.NewPassword ?? "";
        var errors = new Dictionary<string, string[]>();
        if (current.Length == 0) errors["currentPassword"] = ["Nhập mật khẩu hiện tại."];
        if (next.Length == 0) errors["newPassword"] = ["Nhập mật khẩu mới."];
        else if (next == current) errors["newPassword"] = ["Mật khẩu mới phải khác mật khẩu hiện tại."];
        if (errors.Count > 0) return ApiProblem.Validation(errors);

        var user = await users.GetUserAsync(http.User);
        if (user is null)
            return ApiProblem.Of(StatusCodes.Status401Unauthorized, "unauthenticated", "Bạn chưa đăng nhập hoặc phiên làm việc đã hết hạn.");
        using var accountLock = await locks.AcquireAsync(user.Id, http.RequestAborted);
        await db.Entry(user).ReloadAsync(http.RequestAborted);
        // Tài khoản bị khoá (kể cả vừa bị khoá trong lúc chờ khoá ở trên) không được đổi mật khẩu để lấy cookie mới.
        if (user.IsDisabled) return await DisabledAsync(http, signIn);
        if (await users.IsLockedOutAsync(user))
            return LockedOut(await users.GetLockoutEndDateAsync(user));

        // Kiểm mật khẩu hiện tại riêng, trước khi sửa entity: lần sai được tính vào bộ đếm khoá tạm như khi đăng nhập,
        // và lần lưu bộ đếm đó không được mang theo thay đổi nào khác.
        if (!await users.CheckPasswordAsync(user, current))
        {
            await users.AccessFailedAsync(user);
            await audit.WriteAsync(http, "password.change_failed", user.UserName, "Đổi mật khẩu thất bại: sai mật khẩu hiện tại.");
            if (await users.IsLockedOutAsync(user))
            {
                var applied = await settings.GetAsync(http.RequestAborted);
                await audit.WriteAsync(http, "login.locked", user.UserName,
                    $"Nhập sai mật khẩu hiện tại {applied.LockoutAttempts} lần khi đổi mật khẩu, tài khoản bị tạm khoá {applied.LockoutMinutes} phút.");
                return LockedOut(await users.GetLockoutEndDateAsync(user));
            }
            return ApiProblem.Validation("currentPassword", "Mật khẩu hiện tại không đúng.");
        }

        // Gỡ cờ và bộ đếm sai trong cùng lần lưu mật khẩu mới: đổi không thành công thì không có gì được lưu.
        // Gặp xung đột ghi (admin vừa khoá, sửa hay đặt lại mật khẩu tài khoản này) thì đọc lại và xử lý theo trạng thái mới:
        // bị khoá thì "disabled", chưa thì thử lại. Contract chỉ cho change-password trả 204, 400, 401.
        IdentityResult result;
        var attempt = 0;
        while (true)
        {
            user.MustChangePassword = false;
            user.AccessFailedCount = 0;
            result = await users.ChangePasswordAsync(user, current, next);
            if (result.Succeeded || !result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure))) break;
            await db.Entry(user).ReloadAsync(http.RequestAborted);
            if (user.IsDisabled) return await DisabledAsync(http, signIn);
            if (++attempt == 3)
                return ApiProblem.Validation("currentPassword", "Tài khoản vừa được cập nhật. Vui lòng thử lại.");
        }
        if (!result.Succeeded)
        {
            var field = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)) ? "currentPassword" : "newPassword";
            var messages = result.Errors.Select(e => e.Description).ToArray();
            return ApiProblem.Validation(new Dictionary<string, string[]> { [field] = messages }, messages[0]);
        }

        // Đổi mật khẩu đã đổi security stamp: cấp lại cookie cho phiên này (claim must_change_password = false).
        // Phiên ở máy khác bị huỷ trong ≤ 1 phút.
        try
        {
            await signIn.RefreshSignInAsync(user);
        }
        catch (InvalidOperationException)
        {
            // Admin khoá tài khoản đúng lúc mật khẩu vừa đổi: AppSignInManager từ chối cấp cookie mới.
            await audit.WriteAsync(http, "password.change", user.UserName, "Đổi mật khẩu (tài khoản bị khoá ngay sau đó).");
            return await DisabledAsync(http, signIn);
        }
        await audit.WriteAsync(http, "password.change", user.UserName, "Đổi mật khẩu.");
        return Results.NoContent();
    }

    private static async Task<IResult> DisabledAsync(HttpContext http, SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();
        http.Response.Cookies.Delete(AuthSetup.XsrfCookie, new CookieOptions { Path = "/" });
        return ApiProblem.Of(StatusCodes.Status401Unauthorized, "disabled", "Tài khoản đã bị khoá. Liên hệ quản trị hệ thống.");
    }

    /// <summary>
    /// Đọc body JSON bằng tay cho 2 endpoint dùng được khi chưa đăng nhập hoặc khi đang bị bắt đổi mật khẩu.
    /// Nếu để framework bind, endpoint mang metadata "chỉ nhận JSON"; request sai Content-Type khi đó bị routing chuyển sang
    /// endpoint 415 dựng sẵn, và endpoint đó không có AllowAnonymous/AllowDuringPasswordChange nên trả 401 hoặc 403 thay vì 415.
    /// </summary>
    private static async Task<(T? Body, IResult? Error)> ReadJsonAsync<T>(HttpContext http) where T : class
    {
        if (!http.Request.HasJsonContentType())
            return (null, ApiProblem.Of(StatusCodes.Status415UnsupportedMediaType, "unsupported_media_type", "Chỉ nhận dữ liệu dạng JSON."));
        try
        {
            return (await http.Request.ReadFromJsonAsync<T>(http.RequestAborted), null);
        }
        catch (JsonException)
        {
            return (null, ApiProblem.Validation("body", "Dữ liệu gửi lên không đúng dạng JSON."));
        }
        catch (InvalidOperationException)
        {
            // Content-Type là JSON nhưng charset lạ (vd "application/json; charset=bogus"): không đọc được, không phải lỗi server.
            return (null, ApiProblem.Of(StatusCodes.Status415UnsupportedMediaType, "unsupported_media_type", "Chỉ nhận dữ liệu dạng JSON (UTF-8)."));
        }
    }

    private static IResult InvalidCredentials() =>
        ApiProblem.Of(StatusCodes.Status401Unauthorized, "invalid_credentials", "Sai tên đăng nhập hoặc mật khẩu.");

    private static IResult LockedOut(DateTimeOffset? lockoutEnd)
    {
        var extensions = new Dictionary<string, object?>();
        if (lockoutEnd is { } end)
            extensions["retryAfterSeconds"] = Math.Max(1, (int)Math.Ceiling((end - DateTimeOffset.UtcNow).TotalSeconds));
        return ApiProblem.Of(StatusCodes.Status401Unauthorized, "locked_out",
            "Tài khoản đang bị tạm khoá vì nhập sai mật khẩu nhiều lần.", extensions);
    }
}
