using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Contracts;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Sync;

/// <summary>Luật "đến hạn" của lịch đồng bộ tự động (contract v1.11 mục 12.5). Dùng chung cho API lịch và <see cref="SyncScheduler"/>.</summary>
public static class SyncScheduleRules
{
    /// <summary>Các khoảng được chọn. Đổi danh sách này phải đổi contract mục 12.5 và ô chọn ở FE cùng lúc.</summary>
    public static readonly int[] IntervalHours = [1, 2, 3, 4, 6, 8, 12, 24];

    /// <summary>(v1.13) Số ngày lấy lại được chọn; null là "từ đầu tháng trước". Đổi danh sách này phải đổi contract mục 12.5 và FE cùng lúc.</summary>
    public static readonly int[] LookbackDays = [1, 3, 7, 15, 30, 45, 60, 90];

    /// <summary>
    /// Ngày bắt đầu khi đồng bộ không gửi <c>from</c> (contract v1.13 mục 12.1). <paramref name="lastTo"/>: <c>to</c> lớn nhất đã thành công.
    /// Lùi N ngày vẫn không sau <paramref name="lastTo"/>: lâu không đồng bộ thì lấy nối từ ngày cuối đã có, không để hở.
    /// Không trước <see cref="TosRules.FirstSyncFrom"/> (v1.14): ngày mặc định không được tự gây lỗi 400, lịch tự động sẽ lỗi mãi.
    /// </summary>
    public static DateOnly DefaultFrom(DateOnly? lastTo, int? lookbackDays, DateOnly today)
    {
        if (lastTo is not { } last) return TosRules.FirstSyncFrom;
        var from = lookbackDays is { } n ? Min(today.AddDays(-n), last) : TosRules.MonthOf(last).AddMonths(-1);
        return from < TosRules.FirstSyncFrom ? TosRules.FirstSyncFrom : from;

        static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
    }

    public static string LookbackLabel(int? lookbackDays) =>
        lookbackDays is { } n ? $"lấy lại {n} ngày" : "lấy lại từ đầu tháng trước";

    /// <summary>Chu kỳ kiểm của máy chủ chạy nền.</summary>
    public static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Đến hạn khi bật và chưa chạy lần nào, hoặc đã qua <c>lastRunAt + intervalHours</c>. <paramref name="lastRunAtUtc"/> là lần chạy gần nhất
    /// bất kể bấm tay hay tự động, thành công hay lỗi: vừa bấm tay thì không chạy lại ngay, và lần lỗi không làm dội TOS mỗi phút.
    /// </summary>
    public static bool IsDue(SyncSchedule schedule, DateTime? lastRunAtUtc, DateTime nowUtc) =>
        schedule.Enabled && (lastRunAtUtc is not { } last || nowUtc >= last.AddHours(schedule.IntervalHours));

    /// <summary>Null khi tắt. Mốc đến hạn còn ở tương lai thì là mốc đó; chưa chạy lần nào hoặc đã qua mốc thì là lần kiểm kế tiếp.</summary>
    public static DateTime? NextRunAt(SyncSchedule schedule, DateTime? lastRunAtUtc, DateTime nowUtc)
    {
        if (!schedule.Enabled) return null;
        if (lastRunAtUtc is { } last && last.AddHours(schedule.IntervalHours) is var due && due > nowUtc) return due;
        return nowUtc + CheckEvery;
    }

    /// <summary>
    /// Giờ bắt đầu của lần chạy gần nhất (mọi loại, mọi trạng thái). Id tăng theo thứ tự bắt đầu vì dòng lịch sử được chèn khi đã giữ khoá
    /// (<see cref="TosSynchronizer"/>), nên lấy theo khoá chính thay vì quét MAX(StartedAtUtc).
    /// </summary>
    public static Task<DateTime?> LastRunAtAsync(PortDbContext db, CancellationToken ct) =>
        db.SyncRuns.OrderByDescending(r => r.Id).Select(r => (DateTime?)r.StartedAtUtc).FirstOrDefaultAsync(ct);

    /// <summary>
    /// Dòng lịch. Migration đã chèn sẵn; vẫn trả mặc định (tắt, 2 giờ) nếu dòng bị xoá tay, để GET không 500 và máy chủ nền coi như tắt.
    /// </summary>
    public static async Task<SyncSchedule> LoadAsync(PortDbContext db, CancellationToken ct) =>
        await db.SyncSchedules.FirstOrDefaultAsync(s => s.Id == SyncSchedule.SingletonId, ct) ?? new SyncSchedule { Id = SyncSchedule.SingletonId };

    public static async Task<SyncScheduleDto> DtoAsync(PortDbContext db, DateTime nowUtc, CancellationToken ct)
    {
        var schedule = await LoadAsync(db, ct);
        var last = await LastRunAtAsync(db, ct);
        return new SyncScheduleDto(schedule.Enabled, schedule.IntervalHours, schedule.LookbackDays, IsoTime.Utc(NextRunAt(schedule, last, nowUtc)), IsoTime.Utc(last),
            schedule.UpdatedBy, IsoTime.Utc(schedule.UpdatedAtUtc));
    }
}

/// <summary>Lịch đồng bộ tự động hiện tại (contract v1.11 mục 12.5).</summary>
public sealed record GetSyncScheduleQuery : IQuery<Result<SyncScheduleDto>>;

public sealed class GetSyncScheduleHandler(IDbContextFactory<PortDbContext> factory, TimeProvider time)
    : IQueryHandler<GetSyncScheduleQuery, Result<SyncScheduleDto>>
{
    public async ValueTask<Result<SyncScheduleDto>> Handle(GetSyncScheduleQuery query, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await SyncScheduleRules.DtoAsync(db, time.GetUtcNow().UtcDateTime, cancellationToken);
    }
}

/// <summary>Lưu lịch đồng bộ tự động. Gửi lại đúng cấu hình cũ vẫn lưu và ghi nhật ký (contract v1.11).</summary>
public sealed record UpdateSyncScheduleCommand(SyncScheduleRequest? Body, AdminActor Actor) : ICommand<Result<SyncScheduleDto>>;

public sealed class UpdateSyncScheduleHandler(IDbContextFactory<PortDbContext> factory, AuditLog audit, TimeProvider time)
    : ICommandHandler<UpdateSyncScheduleCommand, Result<SyncScheduleDto>>
{
    public async ValueTask<Result<SyncScheduleDto>> Handle(UpdateSyncScheduleCommand command, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (command.Body?.Enabled is null)
            errors["enabled"] = ["Phải chọn bật hoặc tắt đồng bộ tự động."];
        if (command.Body?.IntervalHours is not { } h || !SyncScheduleRules.IntervalHours.Contains(h))
            errors["intervalHours"] = [$"Khoảng đồng bộ phải là một trong: {string.Join(", ", SyncScheduleRules.IntervalHours)} giờ."];
        if (command.Body?.LookbackDays is { } d && !SyncScheduleRules.LookbackDays.Contains(d))
            errors["lookbackDays"] = [$"Số ngày lấy lại phải là một trong: {string.Join(", ", SyncScheduleRules.LookbackDays)} ngày, hoặc để trống (từ đầu tháng trước)."];
        if (errors.Count > 0) return ApiError.Validation(errors);

        var now = time.GetUtcNow().UtcDateTime;
        var enabled = command.Body!.Enabled!.Value;
        var interval = command.Body.IntervalHours!.Value;
        var lookback = command.Body.LookbackDays;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        // Chỉ UPDATE dòng có sẵn (migration chèn): 2 lần lưu cùng lúc thì lần sau thắng, không lần nào vỡ khoá chính.
        var updated = await db.SyncSchedules.Where(s => s.Id == SyncSchedule.SingletonId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Enabled, enabled)
            .SetProperty(x => x.IntervalHours, interval)
            .SetProperty(x => x.LookbackDays, lookback)
            .SetProperty(x => x.UpdatedBy, command.Actor.UserName)
            .SetProperty(x => x.UpdatedAtUtc, now), cancellationToken);
        if (updated == 0)
        {
            // Chỉ khi dòng bị xoá tay khỏi DB: chèn lại. Không xảy ra khi DB đi đúng migration, giữ để PUT không âm thầm "thành công" mà không lưu.
            db.SyncSchedules.Add(new SyncSchedule
            {
                Id = SyncSchedule.SingletonId, Enabled = enabled, IntervalHours = interval, LookbackDays = lookback, UpdatedBy = command.Actor.UserName, UpdatedAtUtc = now,
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await audit.WriteAsync(command.Actor.Ip, "sync.schedule", command.Actor.UserName,
            (enabled ? $"Bật, mỗi {interval} giờ" : "Tắt") + ", " + SyncScheduleRules.LookbackLabel(lookback));
        return await SyncScheduleRules.DtoAsync(db, now, cancellationToken);
    }
}
