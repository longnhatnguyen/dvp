using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Contracts;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Sync;

/// <summary>Chạy đồng bộ TOS cho 1 khoảng ngày (contract mục 12.1). Lịch tự động gửi đúng command này (contract v1.11 mục 12.5).</summary>
public sealed record RunTosSyncCommand(SyncRequest? Body, AdminActor Actor) : ICommand<Result<SyncRunDto>>
{
    /// <summary>Chỉ lịch tự động đặt: điều kiện kiểm lại khi đã giữ khoá (<see cref="TosSynchronizer.RunAsync"/>). Bấm tay để null.</summary>
    public Func<CancellationToken, Task<bool>>? StillDue { get; init; }
}

public sealed class RunTosSyncHandler(TosSynchronizer synchronizer, IDbContextFactory<PortDbContext> factory, AuditLog audit, TimeProvider time)
    : ICommandHandler<RunTosSyncCommand, Result<SyncRunDto>>
{
    private const int MaxDays = 1096;

    /// <summary>
    /// Giới hạn thời gian cả lần chạy. Không theo RequestAborted: người bấm đóng trình duyệt không được làm hỏng một lần
    /// đồng bộ đang ghi dở (transaction vẫn bảo vệ số, nhưng lịch sử sẽ ghi lỗi vô cớ).
    /// </summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    public async ValueTask<Result<SyncRunDto>> Handle(RunTosSyncCommand command, CancellationToken cancellationToken)
    {
        var today = TosRules.TodayInVietnam(time);
        if (!SyncDates.TryParseDay(command.Body?.From, out var fromInput))
            return ApiError.Validation("from", "Ngày bắt đầu phải có dạng yyyy-MM-dd.");
        if (!SyncDates.TryParseDay(command.Body?.To, out var toInput))
            return ApiError.Validation("to", "Ngày kết thúc phải có dạng yyyy-MM-dd.");

        var to = toInput ?? today;
        var from = fromInput ?? await DefaultFromAsync(today, cancellationToken);
        // Chỉ gửi `to`, và `to` cũ hơn lần đồng bộ gần nhất: `from` mặc định sẽ sau `to`. Lấy đầu tháng của `to` (contract v1.5).
        if (fromInput is null && from > to) from = TosRules.MonthOf(to);
        if (to > today) return ApiError.Validation("to", "Ngày kết thúc không được sau hôm nay.");
        // (v1.14) Bản chép thô là gương của TOS từ FirstSyncFrom: bước (a) chép ngày trước mốc thì về sau bước (b) xoá, số ngày đó hỏng.
        // Kiểm trước độ dài (review I6): khoảng quá dài vì bắt đầu quá sớm thì lỗi đúng là mốc. Chỉ gửi `to` thì báo ở ô người dùng đã nhập.
        if (from < TosRules.FirstSyncFrom)
            return ApiError.Validation(fromInput is null ? "to" : "from", "Dữ liệu chỉ đồng bộ từ 01/12/2024.");
        if (from > to) return ApiError.Validation("from", "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        if (to.DayNumber - from.DayNumber + 1 > MaxDays) return ApiError.Validation("to", $"Mỗi lần chỉ đồng bộ tối đa {MaxDays} ngày.");

        using var timeout = new CancellationTokenSource(Timeout);
        var outcome = await synchronizer.RunAsync(from, to, command.Actor.UserName, timeout.Token, command.StillDue);
        if (outcome.IsBusy)
            return ApiError.Conflict("sync_running", "Đang có một lần đồng bộ TOS chạy. Vui lòng chờ xong rồi thử lại.");

        var run = outcome.Run!;
        var ok = run.Status == SyncRun.Succeeded;
        await audit.WriteAsync(command.Actor.Ip, "sync.tos", command.Actor.UserName, ok
            ? $"Đồng bộ TOS {from:dd/MM/yyyy}–{to:dd/MM/yyyy}: thành công, {run.ContainerRows} dòng container, {run.RoroRows} dòng RoRo, {run.VesselRows} chuyến."
            : $"Đồng bộ TOS {from:dd/MM/yyyy}–{to:dd/MM/yyyy}: lỗi. {run.Error}");
        if (!ok)
            return new ApiError(StatusCodes.Status502BadGateway, "sync_failed",
                "Đồng bộ TOS không thành công. Số liệu cũ vẫn giữ nguyên. Xem chi tiết lỗi trong lịch sử đồng bộ.");
        return SyncDtos.Of(run);
    }

    /// <summary>
    /// Theo số ngày lấy lại của lịch (<see cref="SyncScheduleRules.DefaultFrom"/>, contract v1.13). Mặc định: đầu tháng trước tháng chứa ngày cuối
    /// lớn nhất đã đồng bộ thành công, để lấy lại số TOS bị sửa muộn và kỳ ghi nhận của chuyến giáp tháng.
    /// </summary>
    private async Task<DateOnly> DefaultFromAsync(DateOnly today, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var lastTo = await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded).MaxAsync(r => (DateOnly?)r.To, ct);
        var schedule = await SyncScheduleRules.LoadAsync(db, ct);
        return SyncScheduleRules.DefaultFrom(lastTo, schedule.LookbackDays, today);
    }
}
