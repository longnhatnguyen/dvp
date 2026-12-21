using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Data;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Sync;

/// <summary>Kết quả 1 lần kiểm của <see cref="SyncScheduler"/>.</summary>
public enum SchedulerTick
{
    /// <summary>Lịch tắt (hoặc chưa cài).</summary>
    Disabled,
    /// <summary>Lịch bật nhưng chưa qua <c>lastRunAt + intervalHours</c>.</summary>
    NotDue,
    /// <summary>Đã chạy và thành công.</summary>
    Succeeded,
    /// <summary>Đã chạy nhưng lỗi (có dòng lịch sử "failed"). Khác <see cref="Error"/>: lần này tính là một lần chạy, chờ hết khoảng mới chạy lại.</summary>
    Failed,
    /// <summary>Đến hạn nhưng đang có lần chạy khác, hoặc máy chủ khác vừa chạy xong: bỏ qua, phút sau kiểm lại.</summary>
    Busy,
    /// <summary>
    /// Lỗi trong chính vòng kiểm (không đọc được lịch, DB lỗi): chỉ ghi log, coi như tắt ở phút này. Khác <see cref="Failed"/>: không có
    /// dòng lịch sử nào, nên phút sau vẫn kiểm lại như thường.
    /// </summary>
    Error,
}

/// <summary>
/// Đồng bộ TOS tự động, cứ N giờ một lần (contract v1.11 mục 12.5). Mỗi phút đọc lịch; đến hạn thì gửi đúng <see cref="RunTosSyncCommand"/> của
/// nút bấm tay, không from/to: cùng khoảng ngày mặc định, timeout, khoá chống chạy song song, dòng lịch sử và nhật ký <c>sync.tos</c>.
/// </summary>
/// <remarks>
/// Chạy trong tiến trình API: API dừng (deploy, IIS recycle không AlwaysRunning) thì lịch dừng theo. Lần chạy dở khi tắt máy được
/// <see cref="Data.Tos.TosSynchronizer"/> đổi thành "failed" ở lần sau, như bấm tay.
/// </remarks>
public sealed class SyncScheduler(
    IServiceScopeFactory scopes, IDbContextFactory<PortDbContext> factory, TimeProvider time, IConfiguration config, ILogger<SyncScheduler> logger)
    : BackgroundService
{
    /// <summary>Tên người chạy của lần tự động: <c>SyncRunDto.requestedBy</c> và <c>userName</c> trong nhật ký (contract v1.11).</summary>
    public const string AutoUser = "auto";

    /// <summary>Không có tài khoản, không có IP (contract v1.11: nhật ký <c>ip = null</c>).</summary>
    private static readonly AdminActor Actor = new("", AutoUser, null);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("SyncScheduler:Enabled", true))
        {
            logger.LogInformation("Đồng bộ TOS tự động bị tắt bằng cấu hình SyncScheduler:Enabled");
            return;
        }
        using var timer = new PeriodicTimer(SyncScheduleRules.CheckEvery, time);
        try
        {
            do await TickAsync(stoppingToken);
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Máy chủ dừng.
        }
    }

    /// <summary>Một lần kiểm. Không bao giờ ném (trừ khi <paramref name="ct"/> bị huỷ): mọi lỗi ghi log, vòng kiểm chạy tiếp.</summary>
    public async Task<SchedulerTick> TickAsync(CancellationToken ct)
    {
        try
        {
            var (enabled, due) = await CheckAsync(ct);
            if (!enabled) return SchedulerTick.Disabled;
            if (!due) return SchedulerTick.NotDue;

            await using var scope = scopes.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            // Kiểm lại khi đã giữ khoá: máy chủ khác cùng DB có thể vừa chạy xong giữa lúc kiểm ở trên và lúc lấy được khoá.
            var result = await sender.Send(new RunTosSyncCommand(null, Actor) { StillDue = async c => (await CheckAsync(c)).Due }, ct);
            if (result.Error is null) return SchedulerTick.Succeeded;
            switch (result.Error.Status)
            {
                case StatusCodes.Status409Conflict:
                    logger.LogInformation("Đồng bộ TOS tự động: đang có lần chạy khác hoặc vừa chạy xong, bỏ qua");
                    return SchedulerTick.Busy;
                case StatusCodes.Status502BadGateway:
                    logger.LogWarning("Đồng bộ TOS tự động không thành công; chạy lại sau khoảng đã cài");
                    return SchedulerTick.Failed;
                default:
                    // Không gửi from/to nên không có lỗi 400 nào xảy ra được; nếu có là lỗi lập trình, ghi lại thay vì nuốt im lặng.
                    logger.LogError("Đồng bộ TOS tự động bị từ chối: {Code} {Title}", result.Error.Code, result.Error.Title);
                    return SchedulerTick.Error;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Vòng kiểm đồng bộ TOS tự động lỗi; bỏ qua phút này");
            return SchedulerTick.Error;
        }
    }

    private async Task<(bool Enabled, bool Due)> CheckAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var schedule = await SyncScheduleRules.LoadAsync(db, ct);
        if (!schedule.Enabled) return (false, false);
        return (true, SyncScheduleRules.IsDue(schedule, await SyncScheduleRules.LastRunAtAsync(db, ct), time.GetUtcNow().UtcDateTime));
    }
}
