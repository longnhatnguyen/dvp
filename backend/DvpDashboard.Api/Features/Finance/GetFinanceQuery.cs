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
    /// <summary>Lượt tàu cho doanh thu, chi phí trên mỗi TEU.</summary>
    private const PortFactKinds Needs = PortFactKinds.Finance | PortFactKinds.Calls | PortFactKinds.Plans;

    public ValueTask<DashboardResult> Handle(GetFinanceQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Finance, cancellationToken);
}
