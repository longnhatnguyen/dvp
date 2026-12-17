using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;
using Mediator;

namespace DvpDashboard.Api.Features.Finance;

/// <summary>Màn Tài chính.</summary>
public sealed record GetFinanceQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "finance";
}

public sealed class GetFinanceHandler(DashboardService dashboards) : IQueryHandler<GetFinanceQuery, DashboardResult>
{
    /// <summary>Doanh thu; container cho doanh thu trên mỗi TEU.</summary>
    private const PortFactKinds Needs = PortFactKinds.Revenue | PortFactKinds.Containers;

    public ValueTask<DashboardResult> Handle(GetFinanceQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Finance, cancellationToken);
}
