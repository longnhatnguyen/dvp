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
    /// <summary>Container và RoRo đã đồng bộ.</summary>
    private const PortFactKinds Needs = PortFactKinds.Containers | PortFactKinds.Roro;

    public ValueTask<DashboardResult> Handle(GetThroughputQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Throughput, cancellationToken);
}
