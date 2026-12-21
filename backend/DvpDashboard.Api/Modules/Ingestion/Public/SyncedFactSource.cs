using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Public;

/// <summary>1 nhóm container đã đồng bộ, kèm kỳ ghi nhận (<see cref="Month"/>, ngày đầu tháng) của chuyến.</summary>
public sealed record ContainerFact(
    DateOnly WorkDate, DateOnly Month, string ShipKey, string Operator, string JobType, string FullEmpty, string Size, int Boxes, int Teu)
{
    public bool IsThroughput => TosRules.IsThroughput(JobType);
    public bool IsEmpty => FullEmpty == TosRules.Empty;
}

public sealed record RoroFact(
    DateOnly WorkDate, DateOnly Month, string ShipKey, string Operator, string JobType, string CargoClass, int Units, double Tonnes);

/// <summary>
/// 1 chuyến tàu với kỳ ghi nhận (<see cref="Month"/>) và tổng số lần nâng hạ container ở cầu trên mọi ngày đã đồng bộ
/// (mọi tác nghiệp, kể cả đảo chuyển: năng suất giải phóng tàu tính cả đảo chuyển). Giờ theo giờ TOS.
/// </summary>
public sealed record VesselFact(string ShipKey, DateOnly Month, string? Berth, DateTime? Ata, DateTime? BerthDate, DateTime? Atd, int Moves)
{
    /// <summary>Null khi chuyến không hợp lệ cho số thời gian (<see cref="TosRules.BerthHours"/>).</summary>
    public double? BerthHours => TosRules.BerthHours(BerthDate, Atd);
    public double? WaitHours => TosRules.WaitHours(Ata, BerthDate, Atd);
}

public sealed record GateFact(DateOnly Day, int Trucks, double Minutes);

public sealed record DwellFact(DateOnly Day, int Containers, double Days);

public sealed record RevenueFact(DateOnly Day, int Invoices, double Amount);

public sealed record StaffFact(DateOnly Month, int Headcount);

/// <summary>
/// Các khoảng ngày đã đồng bộ thành công. Phân biệt "chưa đồng bộ" (null) với "đã đồng bộ, không có tác nghiệp" (0).
/// </summary>
public sealed record SyncCoverage(IReadOnlyList<DateRange> Runs, DateTime? LastSyncAtUtc)
{
    /// <summary>
    /// Hợp các khoảng đã đồng bộ phủ liền trọn <paramref name="r"/>, kể cả hai đầu. Thiếu 1 ngày là chưa phủ: số của nửa tháng trả ra
    /// như số cả tháng sẽ bị đọc nhầm. Người gọi tự mở rộng đầu khoảng (<see cref="TosRules.CoverageStart"/>) và cắt cuối khoảng.
    /// </summary>
    public bool Covers(DateRange r)
    {
        var next = r.Start;
        foreach (var c in Runs.OrderBy(c => c.Start))
        {
            if (c.Start > next) break;
            if (c.End >= next) next = c.End.AddDays(1);
            if (next > r.End) return true;
        }
        return false;
    }
}

/// <summary>
/// Đọc số TOS đã đồng bộ cho dashboard. Singleton, mỗi lần đọc mở 1 context ngắn hạn. Mỗi hàm đọc đúng 1 nhóm số trong 1 cửa sổ ngày,
/// để màn chỉ nạp nhóm nó cần (<see cref="PortSnapshot"/>).
/// </summary>
public sealed partial class SyncedFactSource(IDbContextFactory<PortDbContext> factory)
{
    // DayNumber; -1 = chưa có lần thành công. int để đọc/ghi nguyên tử giữa các request.
    private int _syncedStartDay = -1;
    private int _syncedEndDay = -1;

    /// <summary>
    /// Ngày đầu, ngày cuối mà các lần đồng bộ thành công đã chạm tới (giữ trong bộ nhớ). Kiểm tham số kỳ chạy đồng bộ và rẻ nên không
    /// truy vấn DB: nạp lúc khởi động và sau mỗi lần đồng bộ thành công (<see cref="RefreshAsync"/>).
    /// Đầu chỉ lùi, cuối chỉ tiến: lần đồng bộ thành công không bao giờ bị xoá, nên kỳ đã hợp lệ thì vẫn hợp lệ ở bước handler dựng lại.
    /// </summary>
    public DateOnly? SyncedStart => Day(ref _syncedStartDay);
    public DateOnly? SyncedEnd => Day(ref _syncedEndDay);

    public async Task RefreshAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var succeeded = db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded);
        var start = await succeeded.MinAsync(r => (DateOnly?)r.From, ct);
        var end = await succeeded.MaxAsync(r => (DateOnly?)r.To, ct);
        if (start is not { } s || end is not { } e) return;
        // Ghi kiểu "lấy min/max": 2 lần làm mới chạy chồng nhau không kéo ngược giá trị.
        Exchange(ref _syncedStartDay, s.DayNumber, (candidate, current) => current < 0 || candidate < current);
        Exchange(ref _syncedEndDay, e.DayNumber, (candidate, current) => candidate > current);
    }

    public async Task<SyncCoverage> CoverageAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var runs = await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded)
            .Select(r => new { r.From, r.To, r.FinishedAtUtc }).ToListAsync(ct);
        return new SyncCoverage(runs.Select(r => new DateRange(r.From, r.To)).ToList(), runs.Max(r => r.FinishedAtUtc));
    }

    /// <summary>Giờ đồng bộ thành công gần nhất (UTC), null nếu chưa có.</summary>
    public async Task<DateTime?> LastSyncAtAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded).MaxAsync(r => r.FinishedAtUtc, ct);
    }

    /// <summary>
    /// Nhóm có kỳ ghi nhận trong cửa sổ (số theo tháng) hoặc ngày tác nghiệp trong cửa sổ (lịch theo ngày).
    /// Kỳ ghi nhận = kỳ sửa tay, không có thì kỳ mặc định của chuyến, không có chuyến thì tháng của ngày tác nghiệp.
    /// </summary>
    public async Task<IReadOnlyList<ContainerFact>> ContainersAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await (
            from c in db.ContainerDaily
            join v in db.VesselVisits on c.ShipKey equals v.ShipKey into visits
            from v in visits.DefaultIfEmpty()
            let month = v == null ? c.WorkMonth : v.ManualPeriod ?? v.DefaultPeriod
            where (month >= start && month <= end) || (c.WorkDate >= start && c.WorkDate <= end)
            orderby c.Id
            select new ContainerFact(c.WorkDate, month, c.ShipKey, c.Operator, c.JobType, c.FullEmpty, c.Size, c.Boxes, c.Teu))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RoroFact>> RoroAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await (
            from r in db.RoroDaily
            join v in db.VesselVisits on r.ShipKey equals v.ShipKey into visits
            from v in visits.DefaultIfEmpty()
            let month = v == null ? r.WorkMonth : v.ManualPeriod ?? v.DefaultPeriod
            where (month >= start && month <= end) || (r.WorkDate >= start && r.WorkDate <= end)
            orderby r.Id
            select new RoroFact(r.WorkDate, month, r.ShipKey, r.Operator, r.JobType, r.CargoClass, r.Units, (double)r.Tonnes))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Chuyến có kỳ ghi nhận trong cửa sổ (số theo kỳ) hoặc thời gian nằm cầu chạm cửa sổ (chiếm dụng cầu bến cắt theo ngày).
    /// Số nâng hạ cộng trên mọi ngày đã đồng bộ của chuyến, gom trong DB.
    /// </summary>
    public async Task<IReadOnlyList<VesselFact>> VesselsAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        var startTime = start.ToDateTime(TimeOnly.MinValue);
        var endTime = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await (
            from v in db.VesselVisits
            let month = v.ManualPeriod ?? v.DefaultPeriod
            where (month >= start && month <= end) || (v.BerthDate < endTime && v.Atd > startTime)
            orderby v.ShipKey
            // Truy vấn con theo chỉ mục ShipKey. Chuyến chỉ chở RoRo không có dòng container: SUM ra NULL, nên cộng trên int? rồi ?? 0.
            // Bản trước nối trái với 1 bảng gom nhóm, EF đọc NULL vào int và ném lỗi (500 ở mọi kỳ có chuyến như vậy).
            select new VesselFact(v.ShipKey, month, v.Berth, v.Ata, v.BerthDate, v.Atd,
                db.ContainerDaily.Where(c => c.ShipKey == v.ShipKey).Sum(c => (int?)c.Boxes) ?? 0))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<GateFact>> GatesAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.GateDaily.Where(g => g.Day >= start && g.Day <= end).OrderBy(g => g.Day)
            .Select(g => new GateFact(g.Day, g.Trucks, (double)g.Minutes)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DwellFact>> DwellAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DwellDaily.Where(d => d.Day >= start && d.Day <= end).OrderBy(d => d.Day)
            .Select(d => new DwellFact(d.Day, d.Containers, (double)d.Days)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RevenueFact>> RevenueAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.RevenueDaily.Where(r => r.Day >= start && r.Day <= end).OrderBy(r => r.Day)
            .Select(r => new RevenueFact(r.Day, r.Invoices, (double)r.Amount)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<StaffFact>> StaffAsync(DateRange window, CancellationToken ct)
    {
        var (start, end) = (window.Start, window.End);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.StaffMonthly.Where(s => s.Month >= start && s.Month <= end).OrderBy(s => s.Month)
            .Select(s => new StaffFact(s.Month, s.Headcount)).ToListAsync(ct);
    }

    private static DateOnly? Day(ref int field) => Volatile.Read(ref field) is var day and >= 0 ? DateOnly.FromDayNumber(day) : null;

    private static void Exchange(ref int field, int candidate, Func<int, int, bool> better)
    {
        int current;
        while (better(candidate, current = Volatile.Read(ref field))
               && Interlocked.CompareExchange(ref field, candidate, current) != current) { }
    }
}
