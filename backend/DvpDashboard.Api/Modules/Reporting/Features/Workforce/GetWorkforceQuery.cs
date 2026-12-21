using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using Mediator;

namespace DvpDashboard.Api.Modules.Reporting.Features.Workforce;

/// <summary>Màn Nhân sự &amp; Lương.</summary>
public sealed record GetWorkforceQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "workforce";
}

public sealed class GetWorkforceHandler(DashboardService dashboards) : IQueryHandler<GetWorkforceQuery, DashboardResult>
{
    /// <summary>Chấm công (chỉ nạp cho người xem mọi phòng); container cho năng suất lao động.</summary>
    private const PortFactKinds Needs = PortFactKinds.Staff | PortFactKinds.Containers;

    public ValueTask<DashboardResult> Handle(GetWorkforceQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Workforce, cancellationToken);
}
