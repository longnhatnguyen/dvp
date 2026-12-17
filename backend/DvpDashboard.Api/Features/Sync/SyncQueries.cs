using System.Globalization;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Features.Sync;

/// <summary>Lịch sử đồng bộ, mới nhất trước (contract mục 12.1).</summary>
public sealed record ListSyncRunsQuery(string? Limit) : IQuery<Result<SyncStatusDto>>;

public sealed class ListSyncRunsHandler(IDbContextFactory<PortDbContext> factory) : IQueryHandler<ListSyncRunsQuery, Result<SyncStatusDto>>
{
    public async ValueTask<Result<SyncStatusDto>> Handle(ListSyncRunsQuery query, CancellationToken cancellationToken)
    {
        var limit = 20;
        if (!string.IsNullOrWhiteSpace(query.Limit)
            && (!int.TryParse(query.Limit, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit) || limit is < 1 or > 100))
            return ApiError.Validation("limit", "Số dòng phải từ 1 đến 100.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var runs = await db.SyncRuns.OrderByDescending(r => r.Id).Take(limit).ToListAsync(cancellationToken);
        var lastSuccess = await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded).MaxAsync(r => r.FinishedAtUtc, cancellationToken);
        return new SyncStatusDto(IsoTime.Utc(lastSuccess), runs.Select(SyncDtos.Of).ToList());
    }
}

/// <summary>Chuyến có kỳ ghi nhận hoặc kỳ mặc định bằng tháng đã chọn (contract mục 12.3).</summary>
/// <remarks><paramref name="CanSeeNumbers"/>: người gọi có <c>tab:throughput</c>. Không có thì không đọc số sản lượng, trả null.</remarks>
public sealed record ListVesselsQuery(string? Month, bool CanSeeNumbers) : IQuery<Result<IReadOnlyList<VesselVisitDto>>>;

public sealed class ListVesselsHandler(IDbContextFactory<PortDbContext> factory)
    : IQueryHandler<ListVesselsQuery, Result<IReadOnlyList<VesselVisitDto>>>
{
    public async ValueTask<Result<IReadOnlyList<VesselVisitDto>>> Handle(ListVesselsQuery query, CancellationToken cancellationToken)
    {
        if (!SyncDates.TryParseMonth(query.Month, out var month))
            return ApiError.Validation("month", "Tháng phải có dạng yyyy-MM.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var visits = await db.VesselVisits
            .Where(v => v.DefaultPeriod == month || v.ManualPeriod == month)
            .ToListAsync(cancellationToken);
        var totals = await VesselTotals.LoadAsync(db, visits.Select(v => v.ShipKey).ToList(), query.CanSeeNumbers, cancellationToken);
        return visits
            .OrderBy(v => v.Atd ?? DateTime.MaxValue).ThenBy(v => v.LastWork ?? DateTime.MaxValue).ThenBy(v => v.ShipKey, StringComparer.Ordinal)
            .Select(v => totals.Dto(v))
            .ToList();
    }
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
