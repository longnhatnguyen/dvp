using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using Mediator;

namespace DvpDashboard.Api.Modules.Reporting.Features.Operations;

/// <summary>Màn Hiệu suất khai thác.</summary>
public sealed record GetOperationsQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "operations";
}

public sealed class GetOperationsHandler(DashboardService dashboards) : IQueryHandler<GetOperationsQuery, DashboardResult>
{
    /// <summary>Chuyến tàu (năng suất, thời gian, cầu bến), cổng, lưu bãi.</summary>
    private const PortFactKinds Needs = PortFactKinds.Vessels | PortFactKinds.Gates | PortFactKinds.Dwell;

    public ValueTask<DashboardResult> Handle(GetOperationsQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Operations, cancellationToken);
}
