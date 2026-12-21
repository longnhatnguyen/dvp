using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Operations.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Reporting.Public;
using Mediator;
using static DvpDashboard.Api.Modules.Reporting.Public.ReportFactory;

namespace DvpDashboard.Api.Modules.Reporting.Features.OpsPeriod;

/// <summary>Điều hành Container, chế độ Định kỳ (contract v1.19 mục 20.3).</summary>
public sealed record GetOpcPeriodQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "opc_period";
}

/// <summary>Điều hành Ô tô, chế độ Định kỳ (contract v1.19 mục 20.3).</summary>
public sealed record GetOprPeriodQuery(PeriodRequest Period, AccessScope Scope) : DashboardQuery(Period, Scope)
{
    public override string Tab => "opr_period";
}

public sealed class GetOpcPeriodHandler(DashboardService dashboards) : IQueryHandler<GetOpcPeriodQuery, DashboardResult>
{
    /// <summary>Sản lượng (teu, theo hãng), chuyến (bph), cổng, tác nghiệp thô (năng suất, CY/Shipside), kế hoạch và định mức.</summary>
    private const PortFactKinds Needs =
        PortFactKinds.Containers | PortFactKinds.Vessels | PortFactKinds.Gates | PortFactKinds.ContainerWork | PortFactKinds.Targets;

    public ValueTask<DashboardResult> Handle(GetOpcPeriodQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, OpsPeriodReports.Container, cancellationToken);
}

public sealed class GetOprPeriodHandler(DashboardService dashboards) : IQueryHandler<GetOprPeriodQuery, DashboardResult>
{
    private const PortFactKinds Needs = PortFactKinds.Roro | PortFactKinds.RoroWork | PortFactKinds.RoroYard | PortFactKinds.Targets;

    public ValueTask<DashboardResult> Handle(GetOprPeriodQuery query, CancellationToken cancellationToken) =>
        dashboards.HandleAsync(query, Needs, OpsPeriodReports.Roro, cancellationToken);
}

/// <summary>
/// Thẻ của chế độ Định kỳ (contract v1.19 mục 20.3). Id thẻ = mã gốc thay "." bằng "_" (xem <see cref="PermissionCatalog"/>).
/// Lọc quyền và <c>actions</c> như mọi màn (<see cref="DashboardService"/>).
/// </summary>
public static class OpsPeriodReports
{
    private const string NotSyncedNote = "Chưa đồng bộ số TOS cho kỳ này.";
    private const string SpreadNote = "Kế hoạch tháng chỉ phủ một phần kỳ được phân bổ đều theo ngày.";
    private const string WorkDateNote = "Theo ngày tác nghiệp ở cầu tàu, mọi kiểu kỳ.";

    public static IReadOnlyList<ReportSpec> Container(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = new Lazy<string?>(() => metrics.Covers(ctx.Period.Range) ? null : NotSyncedNote);

        ReportDto Lines(string id)
        {
            var byLine = metrics.Containers(ctx.Slice).GroupBy(c => Label(c.Operator))
                .Select(g => (g.Key, (double)g.Sum(c => c.Teu))).ToList();
            return Ranked(id, "Tỷ lệ sản lượng theo hãng", $"{ctx.Period.Label} · TEU", "TEU", KpiRegistry.Number, 0,
                    uncovered.Value is null ? byLine : [], withShare: true)
                with { Kind = "donut", Note = uncovered.Value };
        }

        ReportDto Productivity(string id)
        {
            var range = ctx.Period.Range;
            var covered = metrics.Covers(range);
            var work = covered ? metrics.ContainerWork(range).ToList() : [];
            double? Of(Func<WorkGroup, bool> where) => covered ? OpsRules.Productivity(OpsRules.ByShip(work.Where(where))) : null;
            var norm = metrics.Targets.Norm(OpsTargetKeys.ContainerBph);
            return new ReportDto(id, "Năng suất nhập, xuất, bình quân", $"{ctx.Period.Label} · moves/giờ", "bar", "moves/giờ",
                KpiRegistry.Number, 1, ["Nhập", "Xuất", "Bình quân"],
                [new SeriesDto("Năng suất", "actual", [Of(w => w.JobType == TosRules.Discharge), Of(w => w.JobType == TosRules.Load), Of(_ => true)])],
                Thresholds: norm is { } n ? [new ThresholdDto("Định mức", n, "target")] : null,
                Note: uncovered.Value ?? WorkDateNote + " Mỗi chuyến: số lần ÷ số giờ từ lần đầu tới lần cuối; gộp = tổng lần ÷ tổng giờ.");
        }

        ReportDto Cy(string id)
        {
            var range = ctx.Period.Range;
            var covered = metrics.Covers(range);
            var byMethod = covered
                ? metrics.ContainerWork(range).GroupBy(w => w.Kind.Trim().ToUpperInvariant()).ToDictionary(g => g.Key, g => (double)g.Sum(w => w.Moves))
                : [];
            string[] groups = [OpsRules.CyLabel, OpsRules.ShipsideLabel, OpsRules.OtherLabel];
            var series = new List<SeriesDto>
            {
                new("Số lần tác nghiệp", "actual",
                    groups.Select(g => covered ? byMethod.Where(m => OpsRules.CyGroup(m.Key) == g).Sum(m => m.Value) : (double?)null).ToList()),
            };
            // Bảng liệt kê từng mã gốc: mỗi mã 1 cột, giá trị nằm ở dòng nhóm của nó.
            series.AddRange(byMethod.OrderByDescending(m => m.Value).Select(m => new SeriesDto(
                m.Key.Length == 0 ? "(trống)" : m.Key, "table",
                groups.Select(g => OpsRules.CyGroup(m.Key) == g ? m.Value : (double?)null).ToList(), "lần", KpiRegistry.Number, 0)));
            return new ReportDto(id, "Tỷ lệ CY / Shipside", $"{ctx.Period.Label} · lần dỡ, xếp", "donut", "lần", KpiRegistry.Number, 0,
                groups, series,
                Note: uncovered.Value ?? WorkDateNote + " Qua bãi = TAU-BAI, giao thẳng = TAU-XE, mã khác vào Khác.");
        }

        return
        [
            new("opc_pd_plan", id => PlanVsActual(ctx, id, "Sản lượng thực tế và kế hoạch", "teu", OpsTargetKeys.ContainerTeuPlan)),
            new("opc_pd_lines", Lines),
            new("opc_pd_productivity", Productivity),
            new("opc_pd_cy", Cy),
        ];
    }

    public static IReadOnlyList<ReportSpec> Roro(ReportContext ctx)
    {
        var metrics = ctx.Metrics;
        var uncovered = new Lazy<string?>(() => metrics.Covers(ctx.Period.Range) ? null : NotSyncedNote);

        ReportDto Makers(string id)
        {
            var byMaker = uncovered.Value is null
                ? metrics.RoroWork(ctx.Slice).GroupBy(w => w.Kind.Length == 0 ? OpsRules.UnknownMaker : w.Kind, StringComparer.OrdinalIgnoreCase)
                    .Select(g => (g.Key, (double)g.Sum(w => w.Moves))).ToList()
                : [];
            return Ranked(id, "Sản lượng và tỷ trọng theo hãng xe", $"{ctx.Period.Label} · xe", "xe", KpiRegistry.Number, 0, byMaker,
                    withShare: true)
                with { Kind = "donut", Note = uncovered.Value };
        }

        return
        [
            new("opr_pd_plan", id => PlanVsActual(ctx, id, "Sản lượng thực tế và kế hoạch", "roro_units", OpsTargetKeys.RoroUnitsPlan)),
            new("opr_pd_makers", Makers),
        ];
    }

    /// <summary>
    /// Thực hiện và kế hoạch theo trục 15.4 (mục 20.3 <c>pd_plan</c>): series <c>actual</c>, <c>plan</c> (role plan), <c>ratio</c> (% hoàn thành,
    /// role ratio). Ô chưa phủ đồng bộ: thực hiện null. Kế hoạch có ở mọi ô đã nhập đủ tháng, kể cả ô sau ngày cuối đã đồng bộ.
    /// </summary>
    private static ReportDto PlanVsActual(ReportContext ctx, string id, string title, string code, string planKey)
    {
        var def = KpiRegistry.Get(code);
        var axis = ctx.Axis;
        var actual = axis.Cells.Select(c => ctx.Metrics.Value(code, ctx.Cell(c.Range))).ToList();
        var plan = axis.Cells.Select(c => ctx.Metrics.Targets.PlanFor(planKey, c.Range)).ToList();
        var ratio = actual.Zip(plan, (a, p) => a is { } x && p is { } y ? PortMetrics.Pct(x, y) : null).ToList();
        return new ReportDto(
            id, title, $"{axis.Subtitle} · {def.Unit}", "plan-vs-actual", def.Unit, def.Format, def.Decimals, axis.Labels,
            [
                new SeriesDto("Thực hiện", "actual", actual),
                new SeriesDto("Kế hoạch", "plan", plan),
                new SeriesDto("% hoàn thành", "ratio", ratio, "%", KpiRegistry.Percent, 1),
            ],
            Highlight: axis.Highlight, KpiCode: code, Note: SpreadNote);
    }
}
