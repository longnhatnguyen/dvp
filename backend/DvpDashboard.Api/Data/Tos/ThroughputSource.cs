using DvpDashboard.Api.Kpi;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Data.Tos;

/// <summary>1 nhóm container đã đồng bộ, kèm kỳ ghi nhận (<see cref="Month"/>, ngày đầu tháng) của chuyến.</summary>
public sealed record ContainerFact(
    DateOnly WorkDate, DateOnly Month, string ShipKey, string Operator, string JobType, string FullEmpty, string Size, int Boxes, int Teu)
{
    public bool IsThroughput => TosRules.IsThroughput(JobType);
    public bool IsEmpty => FullEmpty == TosRules.Empty;
}

public sealed record RoroFact(DateOnly WorkDate, DateOnly Month, string ShipKey, string CargoClass, int Units, double Tonnes);

/// <summary>
/// Số TOS đã đồng bộ cho 1 cửa sổ ngày, cộng các khoảng đã được đồng bộ thành công (<see cref="Coverage"/>) để phân biệt
/// "chưa đồng bộ" (null) với "đã đồng bộ, không có tác nghiệp" (0).
/// </summary>
public sealed record ThroughputData(
    IReadOnlyList<ContainerFact> Containers, IReadOnlyList<RoroFact> Roro, IReadOnlyList<DateRange> Coverage, DateTime? LastSyncAtUtc)
{
    public bool Covers(DateRange r) => Coverage.Any(c => c.Start <= r.End && c.End >= r.Start);
}

/// <summary>Đọc số TOS đã đồng bộ cho dashboard. Singleton, mỗi lần đọc mở 1 context ngắn hạn.</summary>
public sealed class ThroughputSource(IDbContextFactory<PortDbContext> factory)
{
    /// <summary>
    /// Nhóm có kỳ ghi nhận trong cửa sổ (số theo tháng) hoặc ngày tác nghiệp trong cửa sổ (lịch theo ngày).
    /// Kỳ ghi nhận = kỳ sửa tay, không có thì kỳ mặc định của chuyến, không có chuyến thì tháng của ngày tác nghiệp.
    /// </summary>
    public async Task<ThroughputData> LoadAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        await using var db = await factory.CreateDbContextAsync(ct);

        var containers = await (
            from c in db.ContainerDaily
            join v in db.VesselVisits on c.ShipKey equals v.ShipKey into visits
            from v in visits.DefaultIfEmpty()
            let month = v == null ? c.WorkMonth : v.ManualPeriod ?? v.DefaultPeriod
            where (month >= start && month <= end) || (c.WorkDate >= start && c.WorkDate <= end)
            orderby c.Id
            select new ContainerFact(c.WorkDate, month, c.ShipKey, c.Operator, c.JobType, c.FullEmpty, c.Size, c.Boxes, c.Teu))
            .ToListAsync(ct);

        var roro = await (
            from r in db.RoroDaily
            join v in db.VesselVisits on r.ShipKey equals v.ShipKey into visits
            from v in visits.DefaultIfEmpty()
            let month = v == null ? r.WorkMonth : v.ManualPeriod ?? v.DefaultPeriod
            where (month >= start && month <= end) || (r.WorkDate >= start && r.WorkDate <= end)
            orderby r.Id
            select new RoroFact(r.WorkDate, month, r.ShipKey, r.CargoClass, r.Units, (double)r.Tonnes))
            .ToListAsync(ct);

        var (coverage, lastSync) = await StatusAsync(db, ct);
        return new ThroughputData(containers, roro, coverage, lastSync);
    }

    /// <summary>Giờ đồng bộ thành công gần nhất (UTC), null nếu chưa có.</summary>
    public async Task<DateTime?> LastSyncAtAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded).MaxAsync(r => r.FinishedAtUtc, ct);
    }

    private static async Task<(IReadOnlyList<DateRange> Coverage, DateTime? LastSync)> StatusAsync(PortDbContext db, CancellationToken ct)
    {
        var runs = await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded)
            .Select(r => new { r.From, r.To, r.FinishedAtUtc }).ToListAsync(ct);
        return (runs.Select(r => new DateRange(r.From, r.To)).ToList(), runs.Max(r => r.FinishedAtUtc));
    }
}
