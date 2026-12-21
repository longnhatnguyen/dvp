using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting;
using DvpDashboard.Api.Modules.Reporting.Features.Throughput;
using DvpDashboard.Tests.Infrastructure;
using Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>Query màn số liệu đi qua đúng pipeline: log ngoài cùng, rồi kiểm tham số kỳ; không có behavior cache.</summary>
public sealed class QueryPipelineTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    [Fact]
    public void Dashboard_queries_run_logging_then_validation_only()
    {
        // Mediator đăng ký Scoped: lấy từ 1 scope như request thật, không từ root (ValidateScopes chặn ở Development).
        using var services = factory.Services.CreateScope();
        var behaviors = services.ServiceProvider.GetServices<IPipelineBehavior<GetThroughputQuery, DashboardResult>>()
            .Select(b => b.GetType().GetGenericTypeDefinition()).ToList();
        Assert.Equal([typeof(QueryLoggingBehavior<,>), typeof(PeriodValidationBehavior<,>)], behaviors);
    }

    [Theory]
    [InlineData("month", "2026", "13", "plan", "index")]
    [InlineData("realtime", null, null, null, "periodType")]
    [InlineData(null, "abc", null, "bad", "compare")]
    [InlineData(null, "2030", null, null, "year")]
    public async Task Invalid_period_returns_error_for_one_field(string? type, string? year, string? index, string? compare, string field)
    {
        using var services = factory.Services.CreateScope();
        var sender = services.ServiceProvider.GetRequiredService<ISender>();
        var scope = AccessScope.Of(["container.tp_monthly.view"], null);
        var result = await sender.Send(new GetThroughputQuery(new PeriodRequest(type, year, index, compare), scope));
        Assert.Null(result.Dashboard);
        Assert.Equal(field, result.Error?.Field);
    }

    /// <summary>
    /// Tham số kỳ chỉ được kiểm ở PeriodValidationBehavior: sai thì trả lỗi và không gọi bước sau (handler, DB).
    /// Handler không tự kiểm lại, nên bỏ behavior này khỏi pipeline thì test trên ra 500 thay vì 400.
    /// </summary>
    [Fact]
    public async Task Period_validation_behavior_stops_before_handler()
    {
        var behavior = new PeriodValidationBehavior<GetThroughputQuery, DashboardResult>(factory.Services.GetRequiredService<DashboardService>());
        var scope = AccessScope.Of(["container.tp_monthly.view"], null);
        var calls = 0;
        MessageHandlerDelegate<GetThroughputQuery, DashboardResult> next = (_, _) =>
        {
            calls++;
            return ValueTask.FromResult(DashboardResult.Invalid(new ValidationError("next", "đã gọi")));
        };

        var invalid = await behavior.Handle(new GetThroughputQuery(new PeriodRequest("month", "2026", "13", null), scope), next, default);
        Assert.Equal("index", invalid.Error?.Field);
        Assert.Equal(0, calls);

        var valid = await behavior.Handle(new GetThroughputQuery(new PeriodRequest(null, null, null, null), scope), next, default);
        Assert.Equal("next", valid.Error?.Field);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Handler_called_without_pipeline_rejects_invalid_period()
    {
        using var services = factory.Services.CreateScope();
        var handler = services.ServiceProvider.GetRequiredService<GetThroughputHandler>();
        var scope = AccessScope.Of(["container.tp_monthly.view"], null);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await handler.Handle(new GetThroughputQuery(new PeriodRequest("shift", null, null, null), scope), default));
    }
}
