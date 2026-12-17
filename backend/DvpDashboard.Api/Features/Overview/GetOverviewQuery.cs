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
    /// <summary>KPI và cảnh báo của Tổng quan: sản lượng, thời gian tàu, chiếm dụng cầu bến, doanh thu, chấm công.</summary>
    private const PortFactKinds Needs = PortFactKinds.Containers | PortFactKinds.Vessels | PortFactKinds.Revenue | PortFactKinds.Staff;

    public ValueTask<DashboardResult> Handle(GetOverviewQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Overview, cancellationToken);
}
