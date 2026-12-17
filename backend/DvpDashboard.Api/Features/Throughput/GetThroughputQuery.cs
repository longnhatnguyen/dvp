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
    /// <summary>Sản lượng tính từ số TOS đã đồng bộ (không còn đọc lượt tàu mock); kế hoạch (mock) cho cột so sánh.</summary>
    private const PortFactKinds Needs = PortFactKinds.Throughput | PortFactKinds.Plans;

    public ValueTask<DashboardResult> Handle(GetThroughputQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Throughput, cancellationToken);
}
