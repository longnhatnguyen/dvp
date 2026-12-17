using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;
using Mediator;

namespace DvpDashboard.Api.Features.Overview;

/// <summary>Màn Tổng quan.</summary>
public sealed record GetOverviewQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "overview";
}

public sealed class GetOverviewHandler(DashboardService dashboards) : IQueryHandler<GetOverviewQuery, DashboardResult>
{
    /// <summary>Cảnh báo xét mọi KPI người xem được thấy, nên cần mọi nhóm số liệu.</summary>
    private const PortFactKinds Needs = PortFactKinds.All;

    public ValueTask<DashboardResult> Handle(GetOverviewQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Overview, cancellationToken);
}
