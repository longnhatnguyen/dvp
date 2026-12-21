using System.Globalization;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Contracts;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Shared;
using Mediator;

namespace DvpDashboard.Api.Modules.Ingestion.Sync;

/// <summary>
/// API đồng bộ TOS và kỳ ghi nhận chuyến tàu (contract mục 12). Mọi endpoint cần <see cref="Permissions.DataSync"/>.
/// Endpoint chỉ bind input, gửi command/query, đổi kết quả ra HTTP.
/// </summary>
public static class SyncEndpoints
{
    public static RouteGroupBuilder MapSyncEndpoints(this RouteGroupBuilder api)
    {
        var sync = api.MapGroup("/sync").RequirePermission(Permissions.DataSync);
        sync.MapPost("/tos", async (SyncRequest? body, AdminActor actor, ISender sender) =>
            (await sender.Send(new RunTosSyncCommand(body, actor))).ToResult(run => Results.Ok(run)));
        sync.MapGet("/runs", async (string? page, string? pageSize, string? sort, string? dir, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListSyncRunsQuery(page, pageSize, sort, dir), ct)).ToResult(status => Results.Ok(status)));
        // Số của chuyến chỉ trả cho người xem được màn tương ứng (contract v1.9 mục 12.3): container theo màn Sản lượng, RoRo theo màn
        // RoRo; data.sync không đủ.
        sync.MapGet("/vessels", async (string? month, string? @operator, string? q, string? page, string? pageSize, string? sort, string? dir,
                HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListVesselsQuery(month, @operator, q, page, pageSize, sort, dir, NumbersFor(http)), ct))
                .ToResult(list => Results.Ok(list)));
        sync.MapPut("/vessels/{shipKey}/period", async (string shipKey, VesselPeriodRequest? body, AdminActor actor, HttpContext http, ISender sender) =>
            (await sender.Send(new UpdateVesselPeriodCommand(shipKey, body, actor, NumbersFor(http))))
                .ToResult(visit => Results.Ok(visit)));
        // Lịch đồng bộ tự động (contract v1.11 mục 12.5).
        sync.MapGet("/schedule", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetSyncScheduleQuery(), ct)).ToResult(schedule => Results.Ok(schedule)));
        sync.MapPut("/schedule", async (SyncScheduleRequest? body, AdminActor actor, ISender sender) =>
            (await sender.Send(new UpdateSyncScheduleCommand(body, actor))).ToResult(schedule => Results.Ok(schedule)));
        return sync;
    }

    private static VesselNumbers NumbersFor(HttpContext http)
    {
        var scope = AccessScope.From(http.User);
        return new VesselNumbers(Containers: scope.CanView("throughput"), Roro: scope.CanView("roro"));
    }
}

/// <summary>Đọc ngày/tháng từ chuỗi theo đúng định dạng contract.</summary>
internal static class SyncDates
{
    /// <summary>Trống là null (dùng mặc định); sai định dạng là false.</summary>
    public static bool TryParseDay(string? raw, out DateOnly? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        if (!DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return false;
        value = day;
        return true;
    }

    /// <summary>"yyyy-MM" → ngày đầu tháng.</summary>
    public static bool TryParseMonth(string? raw, out DateOnly month)
    {
        month = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        if (!DateOnly.TryParseExact(raw.Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return false;
        month = day;
        return true;
    }

    public static string Month(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

internal static class SyncDtos
{
    public static SyncRunDto Of(SyncRun r) => new(
        r.Id, IsoTime.Utc(r.StartedAtUtc), IsoTime.Utc(r.FinishedAtUtc), SyncDates.Day(r.From), SyncDates.Day(r.To), r.Status,
        r.RequestedBy, r.ContainerRows, r.RoroRows, r.VesselRows, r.GateRows, r.DwellRows, r.RevenueRows, r.StaffRows, r.Error);

    public static VesselVisitDto Of(VesselVisit v, int? teu, int? boxes, int? roroUnits, double? roroTonnes) => new(
        v.ShipKey, v.ShipId,
        v.ShipYear is null && v.ShipVoy is null ? null : $"{v.ShipYear}/{v.ShipVoy}",
        v.Operator, v.Berth,
        Tos(v.Ata), Tos(v.BerthDate), Tos(v.Atd), Tos(v.LastWork),
        SyncDates.Month(v.DefaultPeriod), SyncDates.Month(v.Period), v.ManualPeriod is not null,
        v.ManualReason, v.ManualBy, IsoTime.Utc(v.ManualAtUtc),
        teu, boxes, roroUnits, roroTonnes);

    /// <summary>Giờ TOS (Việt Nam) ra chuỗi UTC.</summary>
    private static string? Tos(DateTime? local) => local is { } t ? IsoTime.Utc(TosRules.ToUtc(t)) : null;
}
