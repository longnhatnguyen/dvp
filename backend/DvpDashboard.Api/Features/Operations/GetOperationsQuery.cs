using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;
using Mediator;

namespace DvpDashboard.Api.Features.Operations;

/// <summary>Màn Hiệu suất khai thác.</summary>
public sealed record GetOperationsQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "operations";
}

public sealed class GetOperationsHandler(DashboardService dashboards) : IQueryHandler<GetOperationsQuery, DashboardResult>
{
    /// <summary>Chỉ tiêu khai thác là số cố định, không cần kế hoạch.</summary>
    private const PortFactKinds Needs = PortFactKinds.Calls | PortFactKinds.Shifts | PortFactKinds.Yard | PortFactKinds.Gates | PortFactKinds.Equipment;

    public ValueTask<DashboardResult> Handle(GetOperationsQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, TabReports.Operations, cancellationToken);
}
