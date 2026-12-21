using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Sync;
using DvpDashboard.Api.Modules.Ingestion.Tos;

namespace DvpDashboard.Api.Modules.Ingestion;

/// <summary>
/// Đồng bộ TOS vào DB dashboard (bản chép <c>tos.*</c>, số tổng hợp, <c>port.SyncRuns</c>, lịch chạy). Sở hữu <see cref="PortDbContext"/>.
/// Module khác đọc số đã đồng bộ qua <c>Ingestion.Public</c> (<see cref="Public.SyncedFactSource"/>, <see cref="Public.DepartmentCatalog"/>).
/// </summary>
public static class IngestionModule
{
    public static IServiceCollection AddIngestionModule(this IServiceCollection services)
    {
        // Số liệu cảng đọc từ SQL Server, schema port (tách khỏi schema auth của tài khoản).
        services.AddPortDatabase();
        // Đồng bộ TOS: nguồn đọc TOS chỉ đọc (test thay bằng bản giả) và bộ đồng bộ. Nguồn đọc số đã đồng bộ đăng ký trong AddPortDatabase.
        services.AddSingleton<ITosSource, SqlTosSource>();
        services.AddSingleton<TosRawCopy>();
        services.AddSingleton<TosSynchronizer>();
        // Đồng bộ tự động theo lịch (contract v1.11 mục 12.5): kiểm mỗi phút trong tiến trình API. Tắt được bằng SyncScheduler:Enabled=false (test).
        services.AddSingleton<SyncScheduler>();
        services.AddHostedService(sp => sp.GetRequiredService<SyncScheduler>());
        return services;
    }

    /// <summary>Đồng bộ TOS (contract mục 12), cần quyền data.sync (v1.9).</summary>
    public static RouteGroupBuilder MapIngestionEndpoints(this RouteGroupBuilder api)
    {
        api.MapSyncEndpoints();
        return api;
    }

    /// <summary>Tạo/nâng cấp DB số liệu cảng, seed danh mục phòng ban, nạp khoảng ngày đã đồng bộ TOS (giới hạn kỳ báo cáo, contract v1.6 mục 8).</summary>
    public static Task InitializeIngestionAsync(this IServiceProvider services) => PortDatabase.InitializeAsync(services);
}
