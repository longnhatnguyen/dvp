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
    /// <summary>
    /// Hợp các khoảng đã đồng bộ phủ trọn <paramref name="r"/> (contract v1.5, mục 8). Phủ một phần là chưa phủ:
    /// số của nửa tháng trả ra như số cả tháng sẽ bị đọc nhầm. Người gọi tự cắt <paramref name="r"/> tới ngày cuối có dữ liệu.
    /// </summary>
    public bool Covers(DateRange r)
    {
        var next = r.Start;
        foreach (var c in Coverage.OrderBy(c => c.Start))
        {
            if (c.Start > next) break;
            if (c.End >= next) next = c.End.AddDays(1);
            if (next > r.End) return true;
        }
        return false;
    }

    /// <summary>Ngày cuối mà các lần đồng bộ thành công đã phủ, null nếu chưa đồng bộ lần nào.</summary>
    public DateOnly? SyncedEnd => Coverage.Count == 0 ? null : Coverage.Max(c => c.End);
}

/// <summary>Đọc số TOS đã đồng bộ cho dashboard. Singleton, mỗi lần đọc mở 1 context ngắn hạn.</summary>
public sealed class ThroughputSource(IDbContextFactory<PortDbContext> factory)
{
    // DayNumber của ngày cuối đã đồng bộ; -1 = chưa có. int để đọc/ghi nguyên tử giữa các request.
    private int _syncedEndDay = -1;

    /// <summary>
    /// Ngày cuối mà các lần đồng bộ thành công đã phủ (giữ trong bộ nhớ). Kiểm tham số kỳ chạy đồng bộ và rẻ nên không truy vấn DB:
    /// nạp lúc khởi động và sau mỗi lần đồng bộ thành công (<see cref="RefreshSyncedEndAsync"/>).
    /// Chỉ tăng: lần đồng bộ thành công không bao giờ bị xoá, nên kỳ đã hợp lệ thì vẫn hợp lệ ở bước handler dựng lại.
    /// </summary>
    public DateOnly? SyncedEnd => Volatile.Read(ref _syncedEndDay) is var day and >= 0 ? DateOnly.FromDayNumber(day) : null;

    public async Task RefreshSyncedEndAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var end = await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded).MaxAsync(r => (DateOnly?)r.To, ct);
        if (end is not { } value) return;
        // Ghi kiểu "lấy max": 2 lần làm mới chạy chồng nhau không kéo lùi giá trị.
        var day = value.DayNumber;
        int current;
        while ((current = Volatile.Read(ref _syncedEndDay)) < day
               && Interlocked.CompareExchange(ref _syncedEndDay, day, current) != current) { }
    }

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
