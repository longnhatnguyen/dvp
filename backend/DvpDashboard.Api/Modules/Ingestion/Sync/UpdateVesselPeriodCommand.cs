using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Contracts;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Sync;

/// <summary>Sửa tay hoặc bỏ sửa tay kỳ ghi nhận của 1 chuyến, lý do bắt buộc (contract mục 12.3).</summary>
/// <remarks><paramref name="Numbers"/>: nhóm số của chuyến người gọi được xem; nhóm không được xem thì null trong response.</remarks>
public sealed record UpdateVesselPeriodCommand(string ShipKey, VesselPeriodRequest? Body, AdminActor Actor, VesselNumbers Numbers)
    : ICommand<Result<VesselVisitDto>>;

public sealed class UpdateVesselPeriodHandler(IDbContextFactory<PortDbContext> factory, AuditLog audit, TimeProvider time)
    : ICommandHandler<UpdateVesselPeriodCommand, Result<VesselVisitDto>>
{
    public const int ReasonMinLength = 5;
    public const int ReasonMaxLength = 500;

    public async ValueTask<Result<VesselVisitDto>> Handle(UpdateVesselPeriodCommand command, CancellationToken cancellationToken)
    {
        var body = command.Body;
        DateOnly? period = null;
        if (!string.IsNullOrWhiteSpace(body?.Period))
        {
            if (!SyncDates.TryParseMonth(body.Period, out var parsed)) return ApiError.Validation("period", "Kỳ phải có dạng yyyy-MM.");
            period = parsed;
        }
        var reason = body?.Reason?.Trim() ?? "";
        if (reason.Length is < ReasonMinLength or > ReasonMaxLength)
            return ApiError.Validation("reason", $"Lý do bắt buộc, từ {ReasonMinLength} đến {ReasonMaxLength} ký tự.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        // Bảng dashboard dùng collation không phân biệt hoa thường; khoá do sync lưu ở dạng chữ hoa.
        var key = command.ShipKey.Trim().ToUpperInvariant();
        var visit = await db.VesselVisits.AsTracking().FirstOrDefaultAsync(v => v.ShipKey == key, cancellationToken);
        if (visit is null) return ApiError.NotFound("Không tìm thấy chuyến tàu. Hãy đồng bộ TOS trước.");

        if (period is { } p && Math.Abs(MonthsBetween(visit.DefaultPeriod, p)) > TosRules.MaxManualShiftMonths)
        {
            // Ngoài ±3 tháng vẫn nhận nếu chuyến thật sự làm hàng trong tháng đó: ATD của TOS có khi ghi nhầm năm
            // (SLAN20241231233805: ATD 31/12/2025, làm hàng 01–02/2025), kỳ mặc định khi đó lệch xa tháng làm hàng.
            var (first, last) = await WorkMonthsAsync(db, visit, cancellationToken);
            if (first is null || p < first || p > last)
                return ApiError.Validation("period",
                    $"Kỳ ghi nhận phải cách kỳ mặc định ({SyncDates.Month(visit.DefaultPeriod)}) tối đa {TosRules.MaxManualShiftMonths} tháng, "
                    + (first is null ? "hoặc nằm trong các tháng chuyến làm hàng."
                        : $"hoặc nằm trong các tháng chuyến làm hàng ({SyncDates.Month(first.Value)} đến {SyncDates.Month(last!.Value)})."));
        }

        var before = visit.Period;
        visit.ManualPeriod = period;
        visit.ManualReason = reason;
        visit.ManualBy = command.Actor.UserName;
        visit.ManualAtUtc = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(command.Actor.Ip, "vessel.period", command.Actor.UserName,
            $"Kỳ ghi nhận chuyến {visit.ShipKey}: {SyncDates.Month(before)} → {SyncDates.Month(visit.Period)}"
            + (period is null ? " (về mặc định)" : "") + $". Lý do: {reason}");

        var totals = await VesselTotals.LoadAsync(db, [visit.ShipKey], command.Numbers, cancellationToken);
        return totals.Dto(visit);
    }

    /// <summary>Tháng tác nghiệp đầu và cuối của chuyến: theo số đã đồng bộ, cộng tháng của lần tác nghiệp cuối mà TOS ghi.</summary>
    private static async Task<(DateOnly? First, DateOnly? Last)> WorkMonthsAsync(PortDbContext db, VesselVisit visit, CancellationToken ct)
    {
        var key = visit.ShipKey;
        // 4 truy vấn nhỏ trên chỉ mục ShipKey; null = không có dòng nào.
        DateOnly?[] months =
        [
            await db.ContainerDaily.Where(c => c.ShipKey == key).MinAsync(c => (DateOnly?)c.WorkMonth, ct),
            await db.ContainerDaily.Where(c => c.ShipKey == key).MaxAsync(c => (DateOnly?)c.WorkMonth, ct),
            await db.RoroDaily.Where(r => r.ShipKey == key).MinAsync(r => (DateOnly?)r.WorkMonth, ct),
            await db.RoroDaily.Where(r => r.ShipKey == key).MaxAsync(r => (DateOnly?)r.WorkMonth, ct),
            visit.LastWork is { } lw ? TosRules.MonthOf(DateOnly.FromDateTime(lw)) : null,
        ];
        var known = months.OfType<DateOnly>().ToList();
        return known.Count == 0 ? (null, null) : (known.Min(), known.Max());
    }

    private static int MonthsBetween(DateOnly a, DateOnly b) => (b.Year - a.Year) * 12 + b.Month - a.Month;
}
