using DvpDashboard.Api.Admin;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using DvpDashboard.Api.Features.Me;
using DvpDashboard.Api.Features.Ops;
using DvpDashboard.Api.Features.Sync;
using DvpDashboard.Api.Features;
using Mediator;
using Microsoft.AspNetCore.HttpLogging;

var builder = WebApplication.CreateBuilder(args);

// Số liệu cảng đọc từ SQL Server, schema port (tách khỏi schema auth của tài khoản).
builder.Services.AddPortDatabase();
// PortMetrics không là singleton: mỗi request tạo 1 bản trên số liệu đã nạp theo kỳ và quyền của người xem (DashboardService).
builder.Services.AddSingleton<DashboardService>();
builder.Services.AddSingleton<LiveService>();
// Đồng bộ TOS: nguồn đọc TOS chỉ đọc (test thay bằng bản giả) và bộ đồng bộ. Nguồn đọc số đã đồng bộ đăng ký trong AddPortDatabase.
builder.Services.AddSingleton<ITosSource, SqlTosSource>();
builder.Services.AddSingleton<TosRawCopy>();
builder.Services.AddSingleton<TosSynchronizer>();
// Đồng bộ tự động theo lịch (contract v1.11 mục 12.5): kiểm mỗi phút trong tiến trình API. Tắt được bằng SyncScheduler:Enabled=false (test).
builder.Services.AddSingleton<SyncScheduler>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SyncScheduler>());
// Mediator (source generator): mỗi màn số liệu và mỗi thao tác quản trị 1 query/command + handler. Log ngoài cùng, rồi kiểm tham số kỳ.
// Scoped: handler quản trị cần UserManager/AuthDbContext của chính request (cùng unit of work với filter GuardPrivilegedTarget);
// Singleton sẽ giữ chúng từ root (captive dependency). Lifetime được sinh lúc biên dịch: đổi ở đây là đổi code sinh ra.
// Không thêm behavior cache: cache theo URL từng làm lộ số liệu giữa người dùng (xem ghi chú no-store bên dưới).
builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.PipelineBehaviors = [typeof(QueryLoggingBehavior<,>), typeof(PeriodValidationBehavior<,>)];
});
// Mọi lỗi có "code" và "title" tiếng Việt, kể cả lỗi do framework sinh (contract mục 1).
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ApiProblem.Customize);
// Tham số sai kiểu (year=abc, year=1&year=2) → 400 ở mọi môi trường. Mặc định Development ném exception → 500.
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
builder.Services.Configure<ExceptionHandlerOptions>(o =>
    o.StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError);
// Access log tối thiểu, không ghi query và body.
builder.Services.AddHttpLogging(o =>
{
    o.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath
        | HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
    o.CombineLogs = true;
});
// Identity + cookie, SQL Server, Data Protection, XSRF, giới hạn tần suất đăng nhập, mặc định mọi endpoint cần đăng nhập.
builder.AddDvpAuth();

var app = builder.Build();

app.UseHttpLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
// Số liệu sẽ khác nhau theo quyền từng người, nên không cho trình duyệt hay proxy lưu lại.
// Không dùng OutputCache: khoá cache theo URL làm lộ dữ liệu giữa người dùng (xem plans/261216-2007-auth-rbac).
app.Use((context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return next(context);
});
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

var api = app.MapGroup("/api");
api.MapAuthEndpoints();
api.MapAdminEndpoints();

api.MapGet("/meta", (DashboardService service, HttpContext http) => service.GetMetaAsync(http.RequestAborted))
    .RequireRateLimiting(AuthSetup.ApiRateLimitPolicy);
// Đồng bộ TOS (contract mục 12), cần quyền data.sync (v1.9).
api.MapSyncEndpoints();
// Bộ lọc đã lưu và yêu thích của chính người đăng nhập (contract v1.15 mục 17).
api.MapMeEndpoints();

// Thứ tự kiểm tra theo contract mục 8: 401 → 403 must_change_password → 404 → 403 forbidden_tab → 400.
// Endpoint chỉ kiểm màn và quyền xem màn, rồi gửi query; tham số kỳ (400) kiểm ở PeriodValidationBehavior.
// year/index nhận dạng chuỗi để "year=abc" trả 400 sau bước kiểm quyền chứ không chặn trước nó.
api.MapGet("/dashboard/{tab}", async (string tab, string? periodType, string? year, string? index, string? compare,
    string? date, string? from, string? to, HttpContext http, ISender sender, AuditLog audit) =>
{
    var scope = AccessScope.From(http.User);
    if (DashboardQuery.For(tab, new PeriodRequest(periodType, year, index, compare, date, from, to), scope) is not { } query)
        return ApiProblem.NotFound($"Không có màn '{tab}'.");
    if (!scope.CanView(tab))
        return ApiProblem.Of(StatusCodes.Status403Forbidden, "forbidden_tab", "Bạn không có quyền xem màn này.");

    var result = await sender.Send(query, http.RequestAborted);
    if (result.Error is { } error)
        return ApiProblem.Validation(error.Field, error.Message);
    var dashboard = result.Dashboard!;

    // Xem số liệu lương hoặc tài chính đều để lại dấu vết (contract mục 8). Ghi ở endpoint, không trong handler:
    // query không có tác dụng phụ, còn nhật ký cần HttpContext (IP, người dùng).
    if (tab is "workforce" or "finance")
    {
        var range = tab == "finance" ? "toàn cảng"
            : scope.Workforce == WorkforceScope.Own ? $"phòng {scope.DepartmentCode}" : "tất cả phòng ban";
        // Cùng người, cùng kỳ, cùng phạm vi chỉ ghi 1 dòng mỗi 10 phút: tải lại trang không làm ngập nhật ký.
        await audit.WriteViewAsync(http, $"view.{tab}", AuditLog.Actor(http),
            $"{dashboard.Period.Label}, so với {char.ToLowerInvariant(dashboard.CompareLabel[0])}{dashboard.CompareLabel[1..]}, phạm vi {range}.");
    }
    return Results.Ok(dashboard);
}).RequireRateLimiting(AuthSetup.ApiRateLimitPolicy);

// Điều hành, chế độ Hiện tại (contract v1.19 mục 20.4): kiểm như /dashboard, không có tham số kỳ, không ghi nhật ký lần xem.
api.MapGet("/live/{tab}", async (string tab, HttpContext http, LiveService live) =>
{
    var scope = AccessScope.From(http.User);
    if (!LiveService.Tabs.Contains(tab))
        return ApiProblem.NotFound($"Không có màn '{tab}'.");
    if (!scope.CanView(tab))
        return ApiProblem.Of(StatusCodes.Status403Forbidden, "forbidden_tab", "Bạn không có quyền xem màn này.");
    return Results.Ok(await live.BuildAsync(tab, scope, http.RequestAborted));
}).RequireRateLimiting(AuthSetup.ApiRateLimitPolicy);
// Kế hoạch và định mức nhập tay (contract v1.19 mục 20.5), cần data.targets.
api.MapTargetsEndpoints();

// Tạo/nâng cấp DB số liệu cảng, seed danh mục phòng ban, nạp khoảng ngày đã đồng bộ TOS (giới hạn kỳ báo cáo, contract v1.6 mục 8).
await PortDatabase.InitializeAsync(app.Services);
// Tạo/nâng cấp DB tài khoản rồi seed. Ngoài Development mà chưa có tài khoản và thiếu Seed__AdminPassword thì dừng ở đây.
await AuthSeeder.InitializeAsync(app);

app.Run();

/// <summary>Mở cho WebApplicationFactory trong project test.</summary>
public partial class Program { }
