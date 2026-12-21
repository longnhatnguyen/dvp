using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using Mediator;

namespace DvpDashboard.Api.Modules.Reporting.Features.Roro;

/// <summary>Màn RoRo (module RoRo, contract v1.7).</summary>
public sealed record GetRoroQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "roro";
}

public sealed class GetRoroHandler(DashboardService dashboards) : IQueryHandler<GetRoroQuery, DashboardResult>
{
    /// <summary>Chỉ RoRo đã đồng bộ: lượt tàu RoRo đếm từ chính các dòng RoRo, không cần bảng chuyến.</summary>
    private const PortFactKinds Needs = PortFactKinds.Roro;

    public ValueTask<DashboardResult> Handle(GetRoroQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Roro, cancellationToken);
}
