using DvpDashboard.Api.Admin;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Features.Sync;

/// <summary>Sửa tay hoặc bỏ sửa tay kỳ ghi nhận của 1 chuyến, lý do bắt buộc (contract mục 12.3).</summary>
public sealed record UpdateVesselPeriodCommand(string ShipKey, VesselPeriodRequest? Body, AdminActor Actor) : ICommand<Result<VesselVisitDto>>;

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
            return ApiError.Validation("period",
                $"Kỳ ghi nhận chỉ được cách kỳ mặc định ({SyncDates.Month(visit.DefaultPeriod)}) tối đa {TosRules.MaxManualShiftMonths} tháng.");

        var before = visit.Period;
        visit.ManualPeriod = period;
        visit.ManualReason = reason;
        visit.ManualBy = command.Actor.UserName;
        visit.ManualAtUtc = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(command.Actor.Ip, "vessel.period", command.Actor.UserName,
            $"Kỳ ghi nhận chuyến {visit.ShipKey}: {SyncDates.Month(before)} → {SyncDates.Month(visit.Period)}"
            + (period is null ? " (về mặc định)" : "") + $". Lý do: {reason}");

        var totals = await VesselTotals.LoadAsync(db, [visit.ShipKey], cancellationToken);
        return totals.Dto(visit);
    }

    private static int MonthsBetween(DateOnly a, DateOnly b) => (b.Year - a.Year) * 12 + b.Month - a.Month;
}
