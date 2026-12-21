using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DvpDashboard.Api.Modules.Ingestion.Data;

/// <summary>
/// Đăng ký và khởi tạo schema <c>port</c> trong DB SQL Server <see cref="DashboardConnection"/>: danh mục phòng ban và số TOS đã đồng bộ.
/// Không còn số mock (contract v1.6): DB mới chỉ có danh mục, mọi số có sau lần đồng bộ TOS đầu tiên.
/// </summary>
public static class PortDatabase
{
    public static IServiceCollection AddPortDatabase(this IServiceCollection services)
    {
        // Factory (pool) thay vì DbContext scoped: các nguồn đọc là singleton, mỗi truy vấn mở 1 context ngắn hạn.
        // Đọc chuỗi kết nối lúc tạo context đầu tiên, không lúc đăng ký, để cấu hình ghi đè của test có hiệu lực.
        services.AddPooledDbContextFactory<PortDbContext>((sp, o) =>
            o.UseSqlServer(DashboardConnection.Get(sp.GetRequiredService<IConfiguration>()),
                    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", PortDbContext.Schema))
             .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
             // Khoá ID của QUAYJOB, CNTR_DETAILS bản chép là numeric(18, 0) như TOS, khai đúng kiểu cột: cảnh báo "khoá decimal có thể bị
             // cắt" không áp dụng. Bản chép ghi bằng SqlBulkCopy, không qua EF.
             .ConfigureWarnings(w => w.Ignore(SqlServerEventId.DecimalTypeKeyWarning)));
        services.AddSingleton<DepartmentCatalog>();
        services.AddSingleton<SyncedFactSource>();
        return services;
    }

    /// <summary>Migrate, seed danh mục phòng ban còn thiếu, nạp danh mục và khoảng ngày đã đồng bộ.</summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var factory = services.GetRequiredService<IDbContextFactory<PortDbContext>>();
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            await db.Database.MigrateAsync(ct);
            await DepartmentCatalog.SeedAsync(db, ct);
        }
        await services.GetRequiredService<DepartmentCatalog>().LoadAsync(ct);
        // Khoảng ngày đã đồng bộ TOS: giới hạn của kỳ báo cáo (contract v1.6, mục 8).
        await services.GetRequiredService<SyncedFactSource>().RefreshAsync(ct);
    }
}
