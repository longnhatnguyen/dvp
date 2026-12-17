using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;
using Mediator;

namespace DvpDashboard.Api.Features.Workforce;

/// <summary>Màn Nhân sự &amp; Lương.</summary>
public sealed record GetWorkforceQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "workforce";
}

public sealed class GetWorkforceHandler(DashboardService dashboards) : IQueryHandler<GetWorkforceQuery, DashboardResult>
{
    /// <summary>Lương (đã lọc theo phòng trong SQL); lượt tàu cho năng suất lao động và lương/TEU.</summary>
    private const PortFactKinds Needs = PortFactKinds.Workforce | PortFactKinds.Calls | PortFactKinds.Plans;

    public ValueTask<DashboardResult> Handle(GetWorkforceQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Workforce, cancellationToken);
}
