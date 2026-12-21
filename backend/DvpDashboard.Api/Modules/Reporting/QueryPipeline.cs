using System.Diagnostics;
using Mediator;


namespace DvpDashboard.Api.Modules.Reporting;

/// <summary>
/// Kiểm tham số kỳ trước handler; sai thì trả lỗi 400 của đúng 1 trường, không gọi handler, không truy vấn DB.
/// Áp cho mọi query có kỳ báo cáo (<see cref="IPeriodQuery"/>).
/// </summary>
public sealed class PeriodValidationBehavior<TMessage, TResponse>(DashboardService dashboards) : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IPeriodQuery, IMessage
    where TResponse : IValidatedResult<TResponse>
{
    public ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken) =>
        message.Period.Resolve(dashboards).Error is { } error
            ? ValueTask.FromResult(TResponse.Invalid(error))
            : next(message, cancellationToken);
}

/// <summary>
/// Ghi thời gian xử lý từng query. Chỉ ghi tên query, không ghi tham số hay quyền của người xem.
/// Bình thường ở mức Debug; chậm hơn <see cref="SlowThreshold"/> thì Warning; lỗi thì Error rồi ném tiếp.
/// </summary>
public sealed class QueryLoggingBehavior<TMessage, TResponse>(ILogger<QueryLoggingBehavior<TMessage, TResponse>> logger)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
{
    private static readonly TimeSpan SlowThreshold = TimeSpan.FromMilliseconds(500);

    public async ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await next(message, cancellationToken);
            var elapsed = Stopwatch.GetElapsedTime(started);
            if (elapsed > SlowThreshold)
                logger.LogWarning("{Query} chậm: {ElapsedMs:0} ms", typeof(TMessage).Name, elapsed.TotalMilliseconds);
            else
                logger.LogDebug("{Query} xong trong {ElapsedMs:0.0} ms", typeof(TMessage).Name, elapsed.TotalMilliseconds);
            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // người dùng huỷ request: không phải lỗi
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Query} lỗi sau {ElapsedMs:0} ms", typeof(TMessage).Name, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }
}
