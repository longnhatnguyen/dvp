using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Features.Sync;

/// <summary>Lịch sử đồng bộ, mới nhất trước, phân trang (contract v1.6 mục 12.1, 14).</summary>
public sealed record ListSyncRunsQuery(string? Page, string? PageSize, string? Sort, string? Dir) : IQuery<Result<SyncStatusDto>>;

public sealed class ListSyncRunsHandler(IDbContextFactory<PortDbContext> factory) : IQueryHandler<ListSyncRunsQuery, Result<SyncStatusDto>>
{
    private static readonly SortField[] Sorts = [new("startedAt", DescendingByDefault: true)];

    public async ValueTask<Result<SyncStatusDto>> Handle(ListSyncRunsQuery query, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var paging = PageRequest.Parse(query.Page, query.PageSize, query.Sort, query.Dir, 20, Sorts, errors);
        if (errors.Count > 0) return ApiError.Validation(errors);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var total = await db.SyncRuns.CountAsync(cancellationToken);
        var lastSuccess = await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded).MaxAsync(r => r.FinishedAtUtc, cancellationToken);
        // Id tăng theo thứ tự bắt đầu: sắp theo Id vừa đúng startedAt vừa ổn định khi 2 lần bắt đầu cùng giờ.
        var runs = paging.IsBeyond(total) ? [] : await (paging.Descending ? db.SyncRuns.OrderByDescending(r => r.Id) : db.SyncRuns.OrderBy(r => r.Id))
            .Skip((int)paging.Skip).Take(paging.PageSize).ToListAsync(cancellationToken);
        return new SyncStatusDto(IsoTime.Utc(lastSuccess), runs.Select(SyncDtos.Of).ToList(), total, paging.Page, paging.PageSize);
    }
}

/// <summary>
/// Danh sách chuyến (contract v1.6 mục 12.1, 14). <paramref name="Month"/>: kỳ ghi nhận hoặc kỳ mặc định bằng tháng này, để thấy cả
/// chuyến đã bị chuyển sang tháng khác. <paramref name="Operator"/>: hãng, khớp đúng. <paramref name="Q"/>: ShipKey chứa chuỗi này.
/// </summary>
/// <remarks><paramref name="CanSeeNumbers"/>: người gọi có <c>tab:throughput</c>. Không có thì không đọc số sản lượng, trả null.</remarks>
public sealed record ListVesselsQuery(
    string? Month, string? Operator, string? Q, string? Page, string? PageSize, string? Sort, string? Dir, bool CanSeeNumbers)
    : IQuery<Result<PageDto<VesselVisitDto>>>;

public sealed class ListVesselsHandler(IDbContextFactory<PortDbContext> factory)
    : IQueryHandler<ListVesselsQuery, Result<PageDto<VesselVisitDto>>>
{
    private const int MaxSearchLength = 64;

    private static readonly SortField[] Sorts = [new("atd"), new("shipKey"), new("operator"), new("period")];

    public async ValueTask<Result<PageDto<VesselVisitDto>>> Handle(ListVesselsQuery query, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        DateOnly? month = null;
        if (!string.IsNullOrWhiteSpace(query.Month))
        {
            if (SyncDates.TryParseMonth(query.Month, out var parsed)) month = parsed;
            else errors["month"] = ["Tháng phải có dạng yyyy-MM."];
        }
        var search = query.Q?.Trim();
        if (search is { Length: > MaxSearchLength }) errors["q"] = [$"Chuỗi tìm tối đa {MaxSearchLength} ký tự."];
        var paging = PageRequest.Parse(query.Page, query.PageSize, query.Sort, query.Dir, 50, Sorts, errors);
        if (errors.Count > 0) return ApiError.Validation(errors);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var visits = db.VesselVisits.AsQueryable();
        if (month is { } m) visits = visits.Where(v => v.DefaultPeriod == m || v.ManualPeriod == m);
        if (!string.IsNullOrWhiteSpace(query.Operator))
        {
            // Collation của DB không phân biệt hoa thường: so sánh bằng là đủ, không cần ToUpper trong SQL.
            var op = query.Operator.Trim();
            visits = visits.Where(v => v.Operator == op);
        }
        // Contains của EF dịch thành LIKE có escape ký tự đại diện (%, _), không nối chuỗi.
        if (!string.IsNullOrEmpty(search)) visits = visits.Where(v => v.ShipKey.Contains(search));

        var total = await visits.CountAsync(cancellationToken);
        if (paging.IsBeyond(total)) return new PageDto<VesselVisitDto>([], total, paging.Page, paging.PageSize);
        var page = await Ordered(visits, paging).Skip((int)paging.Skip).Take(paging.PageSize).ToListAsync(cancellationToken);
        var totals = await VesselTotals.LoadAsync(db, page.Select(v => v.ShipKey).ToList(), query.CanSeeNumbers, cancellationToken);
        return new PageDto<VesselVisitDto>(page.Select(totals.Dto).ToList(), total, paging.Page, paging.PageSize);
    }

    /// <summary>
    /// Mặc định như trước v1.6: theo ATD, chuyến chưa rời cuối cùng, rồi theo tác nghiệp cuối. Mọi cách sắp kết thúc bằng ShipKey
    /// (khoá chính) để chuyển trang không lặp hay sót chuyến.
    /// </summary>
    private static IQueryable<VesselVisit> Ordered(IQueryable<VesselVisit> visits, PageRequest paging) => (paging.Sort, paging.Descending) switch
    {
        ("shipKey", false) => visits.OrderBy(v => v.ShipKey),
        ("shipKey", true) => visits.OrderByDescending(v => v.ShipKey),
        ("operator", false) => visits.OrderBy(v => v.Operator).ThenBy(v => v.ShipKey),
        ("operator", true) => visits.OrderByDescending(v => v.Operator).ThenBy(v => v.ShipKey),
        ("period", false) => visits.OrderBy(v => v.ManualPeriod ?? v.DefaultPeriod).ThenBy(v => v.ShipKey),
        ("period", true) => visits.OrderByDescending(v => v.ManualPeriod ?? v.DefaultPeriod).ThenBy(v => v.ShipKey),
        (_, false) => visits.OrderBy(v => v.Atd == null).ThenBy(v => v.Atd).ThenBy(v => v.LastWork == null).ThenBy(v => v.LastWork)
            .ThenBy(v => v.ShipKey),
        _ => visits.OrderBy(v => v.Atd == null).ThenByDescending(v => v.Atd).ThenBy(v => v.LastWork == null)
            .ThenByDescending(v => v.LastWork).ThenBy(v => v.ShipKey),
    };
}

/// <summary>
/// Sản lượng của từng chuyến trên mọi ngày đã đồng bộ: TEU và số cont dỡ/xếp, số xe và tấn RoRo.
/// Người gọi không được xem màn Sản lượng thì không truy vấn, các trường số là null.
/// </summary>
internal sealed class VesselTotals
{
    private static readonly VesselTotals Hidden = new(null, null);

    private readonly Dictionary<string, (int Teu, int Boxes)>? _containers;
    private readonly Dictionary<string, (int Units, decimal Tonnes)>? _roro;

    private VesselTotals(Dictionary<string, (int, int)>? containers, Dictionary<string, (int, decimal)>? roro) =>
        (_containers, _roro) = (containers, roro);

    public static async Task<VesselTotals> LoadAsync(PortDbContext db, List<string> keys, bool canSeeNumbers, CancellationToken ct)
    {
        if (!canSeeNumbers) return Hidden;
        var containers = await db.ContainerDaily
            .Where(c => keys.Contains(c.ShipKey) && (c.JobType == TosRules.Discharge || c.JobType == TosRules.Load))
            .GroupBy(c => c.ShipKey)
            .Select(g => new { g.Key, Teu = g.Sum(c => c.Teu), Boxes = g.Sum(c => c.Boxes) })
            .ToDictionaryAsync(x => x.Key, x => (x.Teu, x.Boxes), ct);
        var roro = await db.RoroDaily
            .Where(r => keys.Contains(r.ShipKey))
            .GroupBy(r => r.ShipKey)
            .Select(g => new { g.Key, Units = g.Sum(r => r.Units), Tonnes = g.Sum(r => r.Tonnes) })
            .ToDictionaryAsync(x => x.Key, x => (x.Units, x.Tonnes), ct);
        return new VesselTotals(containers, roro);
    }

    public VesselVisitDto Dto(VesselVisit v)
    {
        if (_containers is null || _roro is null) return SyncDtos.Of(v, null, null, null, null);
        var (teu, boxes) = _containers.GetValueOrDefault(v.ShipKey);
        var (units, tonnes) = _roro.GetValueOrDefault(v.ShipKey);
        return SyncDtos.Of(v, teu, boxes, units, (double)tonnes);
    }
}
