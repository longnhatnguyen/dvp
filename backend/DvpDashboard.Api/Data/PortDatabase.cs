using DvpDashboard.Api.Data.Mock;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Data;

/// <summary>
/// Đăng ký và khởi tạo số liệu cảng (schema <c>port</c> trong DB SQL Server <see cref="DashboardConnection"/>).
/// Lần chạy đầu (DB trống) seed bằng chính bộ sinh mock, nên số liệu trùng y bản trong bộ nhớ.
/// </summary>
public static class PortDatabase
{
    public static IServiceCollection AddPortDatabase(this IServiceCollection services)
    {
        // Factory (pool) thay vì DbContext scoped: nguồn dữ liệu là singleton, mỗi truy vấn mở 1 context ngắn hạn.
        // Đọc chuỗi kết nối lúc tạo context đầu tiên, không lúc đăng ký, để cấu hình ghi đè của test có hiệu lực.
        services.AddPooledDbContextFactory<PortDbContext>((sp, o) =>
            o.UseSqlServer(DashboardConnection.Get(sp.GetRequiredService<IConfiguration>()),
                    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", PortDbContext.Schema))
             .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));
        services.AddSingleton<EfPortDataSource>();
        services.AddSingleton<IPortDataSource>(sp => sp.GetRequiredService<EfPortDataSource>());
        return services;
    }

    /// <summary>Migrate, seed nếu DB chưa có số liệu (chạy lại không sinh trùng), rồi nạp danh mục cho nguồn dữ liệu.</summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var factory = services.GetRequiredService<IDbContextFactory<PortDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.MigrateAsync(ct);
        await SeedAsync(db, ct);
        await services.GetRequiredService<EfPortDataSource>().LoadCatalogAsync(ct);
    }

    /// <summary>
    /// Ghi toàn bộ bộ dữ liệu mock trong 1 transaction: dừng giữa chừng thì không còn dòng nào, lần sau seed lại từ đầu.
    /// Thứ tự ghi = thứ tự trong list mock; khoá tự tăng giữ thứ tự đó cho truy vấn (xem <see cref="PortDbContext"/>).
    /// </summary>
    public static async Task SeedAsync(PortDbContext db, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.GateDays.AnyAsync(ct)) return;

        var mock = new MockPortDataSource();
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        AddInOrder(db, mock.Departments);
        AddInOrder(db, MockPortDataSource.BerthNames.Select(n => new Berth(n)));
        AddInOrder(db, mock.VesselCalls);
        AddInOrder(db, mock.CraneShifts);
        AddInOrder(db, mock.YardDays);
        AddInOrder(db, mock.GateDays);
        AddInOrder(db, mock.Equipment);
        AddInOrder(db, mock.Workforce);
        var id = 0L;
        foreach (var line in mock.Finance.SelectMany(ToLines))
        {
            line.Id = ++id;
            db.FinanceLines.Add(line);
        }
        AddInOrder(db, mock.Plans);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        await tx.CommitAsync(ct);
    }

    /// <summary>
    /// Gán khoá 1..n theo thứ tự list. Không để DB tự tăng (cột khoá là ValueGeneratedNever): EF có thể sắp lại lệnh
    /// INSERT trong 1 lô, khi đó thứ tự khoá không còn là thứ tự sinh.
    /// </summary>
    private static void AddInOrder<T>(PortDbContext db, IEnumerable<T> rows) where T : class
    {
        var id = 0L;
        foreach (var row in rows)
        {
            var entry = db.Add(row);
            entry.Property(PortDbContext.IdColumn).CurrentValue = ++id;
        }
    }

    private static IEnumerable<FinanceLine> ToLines(FinanceMonth f) =>
        f.Revenue.Select(kv => new FinanceLine { Month = f.Month, Kind = FinanceLine.Revenue, Item = kv.Key, Amount = kv.Value })
            .Concat(f.Cost.Select(kv => new FinanceLine { Month = f.Month, Kind = FinanceLine.Cost, Item = kv.Key, Amount = kv.Value }));
}
