using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Features;
using DvpDashboard.Api.Features.Throughput;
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
    [InlineData("week", null, null, null, "periodType")]
    [InlineData(null, "abc", null, "bad", "compare")]
    [InlineData(null, "2030", null, null, "year")]
    public async Task Invalid_period_returns_error_for_one_field(string? type, string? year, string? index, string? compare, string field)
    {
        using var services = factory.Services.CreateScope();
        var sender = services.ServiceProvider.GetRequiredService<ISender>();
        var scope = AccessScope.Of([Permissions.Throughput], null);
        var result = await sender.Send(new GetThroughputQuery(new PeriodRequest(type, year, index, compare), scope));
        Assert.Null(result.Dashboard);
        Assert.Equal(field, result.Error?.Field);
    }
}
