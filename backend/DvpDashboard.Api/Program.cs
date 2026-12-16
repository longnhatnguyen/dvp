using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Mock;
using DvpDashboard.Api.Features;
using DvpDashboard.Api.Kpi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IPortDataSource, MockPortDataSource>();
builder.Services.AddSingleton<PortMetrics>();
builder.Services.AddSingleton<DashboardService>();
builder.Services.AddProblemDetails();
builder.Services.AddOutputCache(o =>
    o.AddBasePolicy(p => p.Expire(TimeSpan.FromMinutes(10)).SetVaryByQuery("*")));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseOutputCache();

var api = app.MapGroup("/api");

api.MapGet("/meta", (DashboardService service) => service.GetMeta()).CacheOutput();

api.MapGet("/dashboard/{tab}", (string tab, string? periodType, int? year, int? index, string? compare, DashboardService service) =>
{
    if (!DashboardService.IsTab(tab))
        return Results.Problem($"Không có tab '{tab}'.", statusCode: StatusCodes.Status404NotFound);

    var period = service.ResolvePeriod(periodType, year, index);
    if (period is null)
        return Results.Problem("Kỳ báo cáo không hợp lệ hoặc nằm ngoài phạm vi dữ liệu.", statusCode: StatusCodes.Status400BadRequest);

    return Results.Ok(service.Build(tab, period, compare == "yoy"));
}).CacheOutput();

// Sinh dữ liệu mock ngay khi khởi động, không để request đầu tiên phải chờ.
app.Services.GetRequiredService<IPortDataSource>();

app.Run();
