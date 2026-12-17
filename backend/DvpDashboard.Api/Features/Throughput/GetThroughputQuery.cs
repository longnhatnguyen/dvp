using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;
using Mediator;

namespace DvpDashboard.Api.Features.Throughput;

/// <summary>Màn Sản lượng.</summary>
public sealed record GetThroughputQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "throughput";
}

public sealed class GetThroughputHandler(DashboardService dashboards) : IQueryHandler<GetThroughputQuery, DashboardResult>
{
    /// <summary>Sản lượng tính từ lượt tàu; kế hoạch cho cột so sánh.</summary>
    private const PortFactKinds Needs = PortFactKinds.Calls | PortFactKinds.Plans;

    public ValueTask<DashboardResult> Handle(GetThroughputQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Throughput, cancellationToken);
}
