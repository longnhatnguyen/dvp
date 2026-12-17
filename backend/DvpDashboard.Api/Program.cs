using System.Globalization;
using DvpDashboard.Api.Admin;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Mock;
using DvpDashboard.Api.Features;
using Microsoft.AspNetCore.HttpLogging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IPortDataSource, MockPortDataSource>();
// DB số liệu cảng (SQLite, tách khỏi DB tài khoản).
builder.Services.AddPortDatabase();
// PortMetrics không còn là singleton: mỗi request tạo 1 bản theo phạm vi quyền của người xem (DashboardService.Build).
builder.Services.AddSingleton<DashboardService>();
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
// Identity + cookie, SQLite, Data Protection, XSRF, giới hạn tần suất đăng nhập, mặc định mọi endpoint cần đăng nhập.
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
// Kiểm phiên với DB: tài khoản bị khoá hoặc đã đăng xuất mất phiên ngay ở request kế tiếp.
app.UseMiddleware<SessionGuardMiddleware>();
app.UseAuthorization();
// Hai middleware dưới đặt sau UseAuthorization: phiên hết hạn phải trả 401, không phải 403 hay 400.
app.UseMiddleware<MustChangePasswordMiddleware>();
app.UseMiddleware<XsrfMiddleware>();

var api = app.MapGroup("/api");
api.MapAuthEndpoints();
api.MapAdminEndpoints();

api.MapGet("/meta", (DashboardService service) => service.GetMeta()).RequireRateLimiting(AuthSetup.ApiRateLimitPolicy);

// Thứ tự kiểm tra theo contract mục 8: 401 → 403 must_change_password → 404 → 403 forbidden_tab → 400.
// year/index nhận dạng chuỗi rồi tự parse, để "year=abc" trả 400 sau bước kiểm quyền chứ không chặn trước nó.
api.MapGet("/dashboard/{tab}", async (string tab, string? periodType, string? year, string? index, string? compare,
    HttpContext http, DashboardService service, AuditLog audit) =>
{
    if (!DashboardService.IsTab(tab))
        return ApiProblem.NotFound($"Không có màn '{tab}'.");
    var scope = AccessScope.From(http.User);
    if (!scope.CanView(tab))
        return ApiProblem.Of(StatusCodes.Status403Forbidden, "forbidden_tab", "Bạn không có quyền xem màn này.");

    if (compare is not (null or "plan" or "yoy"))
        return ApiProblem.Validation("compare", "Chế độ so sánh phải là 'plan' hoặc 'yoy'.");
    if (!TryParseOptionalInt(year, out var yearValue))
        return ApiProblem.Validation("year", "Năm không hợp lệ.");
    if (!TryParseOptionalInt(index, out var indexValue))
        return ApiProblem.Validation("index", "Kỳ không hợp lệ.");

    var period = service.ResolvePeriod(periodType, yearValue, indexValue);
    if (period is null)
    {
        var field = periodType is not (null or "month" or "quarter" or "year") ? "periodType"
            : yearValue is { } y && !service.HasYear(y) ? "year"
            : "index";
        return ApiProblem.Validation(field, "Kỳ báo cáo không hợp lệ hoặc nằm ngoài phạm vi dữ liệu.");
    }

    var dashboard = service.Build(tab, period, compare == "yoy", scope);
    // Xem số liệu lương hoặc tài chính đều để lại dấu vết (contract mục 8).
    if (tab is "workforce" or "finance")
    {
        var range = tab == "finance" ? "toàn cảng"
            : scope.Workforce == WorkforceScope.Own ? $"phòng {scope.DepartmentCode}" : "tất cả phòng ban";
        // Cùng người, cùng kỳ, cùng phạm vi chỉ ghi 1 dòng mỗi 10 phút: tải lại trang không làm ngập nhật ký.
        await audit.WriteViewAsync(http, $"view.{tab}", AuditLog.Actor(http),
            $"{period.Label}, {(compare == "yoy" ? "so cùng kỳ" : "so kế hoạch")}, phạm vi {range}.");
    }
    return Results.Ok(dashboard);
}).RequireRateLimiting(AuthSetup.ApiRateLimitPolicy);

// Sinh dữ liệu mock ngay khi khởi động, không để request đầu tiên phải chờ.
app.Services.GetRequiredService<IPortDataSource>();
// Tạo/nâng cấp DB số liệu cảng; DB trống thì seed từ bộ sinh mock.
await PortDatabase.InitializeAsync(app.Services);
// Tạo/nâng cấp DB tài khoản rồi seed. Ngoài Development mà chưa có tài khoản và thiếu Seed__AdminPassword thì dừng ở đây.
await AuthSeeder.InitializeAsync(app);

app.Run();

// Tham số số nguyên tuỳ chọn: thiếu hoặc rỗng là null; sai kiểu hoặc lặp (year=1&year=2 → "1,2") là lỗi.
static bool TryParseOptionalInt(string? raw, out int? value)
{
    value = null;
    if (string.IsNullOrWhiteSpace(raw)) return true;
    if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return false;
    value = parsed;
    return true;
}

/// <summary>Mở cho WebApplicationFactory trong project test.</summary>
public partial class Program { }
