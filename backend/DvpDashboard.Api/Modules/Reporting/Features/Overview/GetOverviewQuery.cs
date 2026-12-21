using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using Mediator;

namespace DvpDashboard.Api.Modules.Reporting.Features.Overview;

/// <summary>Màn Tổng quan.</summary>
public sealed record GetOverviewQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "overview";
}

public sealed class GetOverviewHandler(DashboardService dashboards) : IQueryHandler<GetOverviewQuery, DashboardResult>
{
    /// <summary>KPI và cảnh báo của Tổng quan (v1.7 chỉ Container và RoRo): sản lượng, thời gian tàu, chiếm dụng cầu bến, RoRo.</summary>
    private const PortFactKinds Needs = PortFactKinds.Containers | PortFactKinds.Vessels | PortFactKinds.Roro;

    public ValueTask<DashboardResult> Handle(GetOverviewQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Overview, cancellationToken);
}
