using DvpDashboard.Api.Modules.Gate;
using DvpDashboard.Api.Modules.Identity;
using DvpDashboard.Api.Modules.Ingestion;
using DvpDashboard.Api.Modules.Operations;
using DvpDashboard.Api.Modules.Reporting;
using DvpDashboard.Api.Modules.Shared;

// Modular monolith: Program chỉ ghép module (Modules/<Tên>/<Tên>Module.cs). Ranh giới giữa module do ArchitectureTests giữ.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddIngestionModule();
builder.Services.AddReportingModule();
builder.Services.AddOperationsModule();
builder.Services.AddGateModule();
// Mediator (source generator): mỗi màn số liệu và mỗi thao tác quản trị 1 query/command + handler, của mọi module. Log ngoài cùng, rồi kiểm tham số kỳ.
// Scoped: handler quản trị cần UserManager/AuthDbContext của chính request (cùng unit of work với filter GuardPrivilegedTarget);
// Singleton sẽ giữ chúng từ root (captive dependency). Lifetime được sinh lúc biên dịch: đổi ở đây là đổi code sinh ra.
// Không thêm behavior cache: cache theo URL từng làm lộ số liệu giữa người dùng (xem ghi chú no-store ở SharedModule).
builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.PipelineBehaviors = [typeof(QueryLoggingBehavior<,>), typeof(PeriodValidationBehavior<,>)];
});
builder.Services.AddSharedModule();
builder.AddIdentityModule();

var app = builder.Build();

app.UseSharedModule();
app.UseIdentityModule();

var api = app.MapGroup("/api");
api.MapIdentityEndpoints();
api.MapIngestionEndpoints();
api.MapReportingEndpoints();
api.MapOperationsEndpoints();
api.MapGateEndpoints();

// DB số liệu cảng trước, DB tài khoản sau (giữ thứ tự cũ).
await app.Services.InitializeIngestionAsync();
await app.Services.InitializeGateAsync();
await app.InitializeIdentityAsync();

app.Run();

/// <summary>Mở cho WebApplicationFactory trong project test.</summary>
public partial class Program { }
