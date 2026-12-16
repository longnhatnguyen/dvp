using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Mock;
using DvpDashboard.Api.Features;
using DvpDashboard.Api.Kpi;
using Microsoft.AspNetCore.HttpLogging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IPortDataSource, MockPortDataSource>();
builder.Services.AddSingleton<PortMetrics>();
builder.Services.AddSingleton<DashboardService>();
builder.Services.AddProblemDetails();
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

var api = app.MapGroup("/api");

api.MapGet("/meta", (DashboardService service) => service.GetMeta());

api.MapGet("/dashboard/{tab}", (string tab, string? periodType, int? year, int? index, string? compare, DashboardService service) =>
{
    if (!DashboardService.IsTab(tab))
        return Results.Problem($"Không có tab '{tab}'.", statusCode: StatusCodes.Status404NotFound);
    if (compare is not (null or "plan" or "yoy"))
        return Results.Problem("Chế độ so sánh phải là 'plan' hoặc 'yoy'.", statusCode: StatusCodes.Status400BadRequest);

    var period = service.ResolvePeriod(periodType, year, index);
    if (period is null)
        return Results.Problem("Kỳ báo cáo không hợp lệ hoặc nằm ngoài phạm vi dữ liệu.", statusCode: StatusCodes.Status400BadRequest);

    return Results.Ok(service.Build(tab, period, compare == "yoy"));
});

// Sinh dữ liệu mock ngay khi khởi động, không để request đầu tiên phải chờ.
app.Services.GetRequiredService<IPortDataSource>();

app.Run();
