using System.Globalization;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Operations.Contracts;
using DvpDashboard.Api.Modules.Operations.Public;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Reporting.Public;
using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Operations;

/// <summary>
/// Chế độ Hiện tại (contract v1.19 mục 20.4). Khối người xem thiếu mã view không có trong response (<c>vessels</c>, <c>trucks</c> = null;
/// thẻ bị bỏ khỏi <c>reports</c>). Số tính tới <c>asOf</c> = lần đồng bộ thành công gần nhất. Giờ TOS là giờ Việt Nam; ra API đổi về UTC như
/// các màn khác, riêng <c>asOf</c> ghi +07:00.
/// </summary>
/// <remarks>
/// Bộ nhớ tạm (mục 20.4 "Bộ nhớ tạm", chốt 21/12): số của mọi khối tính 1 lần với đủ quyền rồi giữ theo (tab, lastSyncAt, phiên bản kế
/// hoạch/định mức); mỗi request chỉ LỌC bản đó theo quyền người xem (<see cref="ForViewer"/>). Bộ nhớ giữ số chưa lọc, không bao giờ giữ
/// response đã lọc của một người. Nhiều request cùng lúc khi chưa có bản tính chung 1 <see cref="Lazy{T}"/>. Chỉ đúng khi chạy 1 instance.
/// </remarks>
public sealed class LiveService(SyncedFactSource facts)
{
    /// <summary>Đủ mọi mã (trừ hr.scope.own, không đi cùng hr.scope.all): bản tính chung có mọi khối, cả biển số.</summary>
    private static readonly AccessScope Everything =
        AccessScope.Of(PermissionCatalog.All.Where(c => c != Permissions.HrScopeOwn), null);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CacheEntry> _cache = new();
    private int _targetsVersion;
    private int _computations;

    private sealed record CacheEntry(DateTime? LastSyncUtc, int TargetsVersion, Lazy<Task<LiveDto>> Value);

    /// <summary>Số lần đã tính thật (không tính lần lấy từ bộ nhớ). Cho test.</summary>
    public int Computations => Volatile.Read(ref _computations);

    /// <summary>Gọi sau khi lưu kế hoạch/định mức (đã commit): lần đọc sau tính lại.</summary>
    public void TargetsChanged() => Interlocked.Increment(ref _targetsVersion);

    public async Task<LiveDto> BuildAsync(string tab, AccessScope scope, CancellationToken ct)
    {
        var lastSyncUtc = await facts.LastSyncAtAsync(ct);
        var version = Volatile.Read(ref _targetsVersion);
        while (true)
        {
            var entry = _cache.GetOrAdd(tab, _ => NewEntry(tab, lastSyncUtc, version));
            // Chỉ thay khi khoá của request mới hơn mục đang có; request chậm (khoá cũ) dùng luôn mục mới.
            var newer = version > entry.TargetsVersion
                || (version == entry.TargetsVersion && Nullable.Compare(lastSyncUtc, entry.LastSyncUtc) > 0);
            if (newer && (entry.LastSyncUtc != lastSyncUtc || entry.TargetsVersion != version))
            {
                var fresh = NewEntry(tab, lastSyncUtc, version);
                if (!_cache.TryUpdate(tab, fresh, entry)) continue; // request khác vừa thay: đọc lại
                entry = fresh;
            }
            LiveDto full;
            try
            {
                full = await entry.Value.Value.WaitAsync(ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Lần tính lỗi không được ở lại bộ nhớ: request sau tính lại.
                _cache.TryRemove(new KeyValuePair<string, CacheEntry>(tab, entry));
                throw;
            }
            return ForViewer(full, scope);
        }
    }

    private CacheEntry NewEntry(string tab, DateTime? lastSyncUtc, int version) =>
        new(lastSyncUtc, version, new Lazy<Task<LiveDto>>(() => ComputeAsync(tab, lastSyncUtc), LazyThreadSafetyMode.ExecutionAndPublication));

    /// <summary>Tính mọi khối với đủ quyền. Không theo hủy của request: bản tính dùng chung cho các request khác đang chờ.</summary>
    private async Task<LiveDto> ComputeAsync(string tab, DateTime? lastSyncUtc)
    {
        Interlocked.Increment(ref _computations);
        var ct = CancellationToken.None;
        var asOf = lastSyncUtc is { } utc ? utc + TosRules.VietnamOffset : (DateTime?)null;
        var ctx = new LiveContext(tab, Everything, asOf, await facts.TargetsAsync(ct));
        var dto = tab == "opc_now" ? await ContainerAsync(ctx, ct) : await RoroAsync(ctx, ct);
        return dto with
        {
            AsOf = asOf?.ToString("yyyy-MM-dd'T'HH:mm:ss'+07:00'", CultureInfo.InvariantCulture),
            LastSyncAt = IsoTime.Utc(lastSyncUtc),
        };
    }

    /// <summary>Lọc bản tính chung theo quyền 1 người (mục 8, 20.4). Trả object mới, không sửa bản trong bộ nhớ.</summary>
    private static LiveDto ForViewer(LiveDto full, AccessScope scope)
    {
        var module = full.Tab[..3];
        LiveTrucksDto? trucks = null;
        if (full.Trucks is { } t && scope.CanViewReport($"{module}_now_trucks"))
        {
            // Biển số là dữ liệu cá nhân (mục 20.1): không có opc.scope.plate thì không ra khỏi API.
            var plate = scope.Has(Permissions.OpcScopePlate);
            trucks = t with { ShowPlate = plate, Rows = plate ? t.Rows : t.Rows.Select(r => r with { TruckNo = null }).ToList() };
        }
        return full with
        {
            Kpis = scope.CanViewSummary(full.Tab) ? full.Kpis : [],
            Vessels = scope.CanViewReport($"{module}_now_vessels") ? full.Vessels : null,
            Trucks = trucks,
            Reports = full.Reports.Where(r => scope.CanViewReport(r.Id)).Select(r => r with { Actions = scope.ReportActions(r.Id) }).ToList(),
        };
    }

    public static readonly IReadOnlyList<string> Tabs = ["opc_now", "opr_now"];

    public const int MaxTruckRows = 200;

    public const string NormLabel = "Định mức";

    private static readonly string[] CompareCategories = ["Hiện tại", "BQ tuần", "BQ tháng", "BQ quý", "BQ năm"];

    private sealed record LiveContext(string Tab, AccessScope Scope, DateTime? AsOf, OpsTargetValues Targets)
    {
        public bool Sees(string reportId) => Scope.CanViewReport(reportId);
        public bool SeesSummary => Scope.CanViewSummary(Tab);
        public ReportDto Finish(ReportDto report) => report with { Source = ReportingLimits.SourceTos, Actions = Scope.ReportActions(report.Id) };
    }

    private async Task<LiveDto> ContainerAsync(LiveContext ctx, CancellationToken ct)
    {
        var bphNorm = ctx.Targets.Norm(OpsTargetKeys.ContainerBph);
        var gateNorm = ctx.Targets.Norm(OpsTargetKeys.GateMinutes);
        var needBerth = ctx.SeesSummary || ctx.Sees("opc_now_vessels") || ctx.Sees("opc_now_compare_bph");
        var berth = ctx.AsOf is not null && needBerth ? await facts.ContainerBerthAsync(ct) : [];
        double? Bph(string? jobType) => OpsRules.Productivity(berth.Where(b => jobType is null || b.JobType == jobType)
            .Select(b => new ShipWork(b.ShipKey, b.Moves, b.First!.Value, b.Last!.Value)));
        var now = (Disch: Bph(TosRules.Discharge), Load: Bph(TosRules.Load), All: Bph(null));

        var needGate = ctx.SeesSummary || ctx.Sees("opc_now_compare_gate");
        var gate = ctx.AsOf is { } asOf && needGate ? await GateAveragesAsync(asOf, ct) : null;

        var kpis = ctx.SeesSummary
            ? new List<KpiValueDto>
            {
                Kpi(ctx, "now_disch_bph", now.Disch, bphNorm),
                Kpi(ctx, "now_load_bph", now.Load, bphNorm),
                Kpi(ctx, "now_bph", now.All, bphNorm),
                Kpi(ctx, "now_truck_minutes", gate?[0], gateNorm),
            }
            : [];

        var vessels = ctx.Sees("opc_now_vessels") ? Vessels(berth, bphNorm) : null;
        LiveTrucksDto? trucks = null;
        if (ctx.Sees("opc_now_trucks"))
        {
            var rows = ctx.AsOf is { } at ? await facts.TrucksInPortAsync(at, gateNorm ?? 0, MaxTruckRows, ct) : [];
            // Biển số là dữ liệu cá nhân (mục 20.1): không có opc.scope.plate thì không ra khỏi API.
            var showPlate = ctx.Scope.Has(Permissions.OpcScopePlate);
            trucks = new LiveTrucksDto(gateNorm, rows.FirstOrDefault()?.Total ?? 0, showPlate, rows.Select(t => new LiveTruckDto(
                showPlate ? t.TruckNo : null, t.Operation, t.CntrNo, t.Location, t.Equipment, IsoTime.Utc(TosRules.ToUtc(t.TimeIn)),
                (int)Math.Min(int.MaxValue, t.Seconds / 60))).ToList());
        }

        var reports = new List<ReportDto>();
        if (ctx.Sees("opc_now_compare_bph"))
        {
            var averages = ctx.AsOf is { } at ? await WorkAveragesAsync(at, roro: false, ct) : null;
            reports.Add(Compare("opc_now_compare_bph", "Năng suất hiện tại và bình quân", "moves/giờ", 1,
                [now.All, .. averages ?? Nulls(4)], bphNorm, ctx.AsOf));
        }
        if (ctx.Sees("opc_now_compare_gate"))
            reports.Add(Compare("opc_now_compare_gate", "Thời gian xe qua cảng hiện tại và bình quân", "phút", 0,
                gate ?? Nulls(5), gateNorm, ctx.AsOf));

        string[] stockIds = ["opc_now_occupancy", "opc_now_stock_type", "opc_now_stock_line"];
        if (stockIds.Any(ctx.Sees))
        {
            var known = ctx.AsOf is not null;
            var stock = ctx.AsOf is { } at ? await facts.ContainerStockAsync(at, ct) : [];
            if (ctx.Sees("opc_now_occupancy"))
            {
                var capacity = known ? await facts.YardCapacityAsync(ct) : null;
                double teu = stock.Sum(s => s.Count * OpsRules.Teu(s.Size));
                reports.Add(Gauge("opc_now_occupancy", "Tỷ lệ lấp đầy bãi", "Bãi container",
                    known && capacity is > 0 ? teu / capacity.Value * 100 : null,
                    [
                        Table("TEU trong bãi", "TEU", known ? teu : null),
                        Table("Sức chứa (ô 20')", "TEU", capacity),
                        Table("Số cont", "cont", known ? stock.Sum(s => s.Count) : null),
                        Table($"Cont quá {OpsRules.LongStayDays} ngày", "cont", known ? stock.Sum(s => s.LongStay) : null),
                    ]));
            }
            if (ctx.Sees("opc_now_stock_type"))
            {
                var groups = OpsRules.StockTypeGroups;
                var byGroup = stock.GroupBy(s => OpsRules.StockTypeGroup(s.CargoType)).ToDictionary(g => g.Key, g => g.ToList());
                double? Of(string g, Func<ContainerStock, double> f) => known ? byGroup.GetValueOrDefault(g)?.Sum(f) ?? 0 : null;
                // Chốt 21/12: kind bar, cột = số cont; TEU chỉ ở bảng (không cộng cont với TEU).
                reports.Add(new ReportDto("opc_now_stock_type", "Tồn bãi theo loại hàng", "Hiện tại · cont", "bar", "cont",
                    KpiRegistry.Number, 0, groups,
                    [
                        new SeriesDto("Số cont", "actual", groups.Select(g => Of(g, s => s.Count)).ToList()),
                        new SeriesDto("TEU", "table", groups.Select(g => Of(g, s => s.Count * OpsRules.Teu(s.Size))).ToList(), "TEU", KpiRegistry.Number, 0),
                    ],
                    Note: "Hàng thường = mã khác các nhóm còn lại; Lạnh = RF; Rỗng = MT; Nguy hiểm, quá khổ = DG, OH, OT, OW."));
            }
            if (ctx.Sees("opc_now_stock_line"))
                reports.Add(ReportFactory.Ranked("opc_now_stock_line", "Tồn bãi theo hãng tàu", "Hiện tại · cont", "cont", KpiRegistry.Number, 0,
                    stock.GroupBy(s => ReportFactory.Label(s.Operator)).Select(g => (g.Key, (double)g.Sum(s => s.Count))).ToList()));
        }

        return new LiveDto(ctx.Tab, null, null, kpis, vessels, trucks, reports.Select(ctx.Finish).ToList());
    }

    private async Task<LiveDto> RoroAsync(LiveContext ctx, CancellationToken ct)
    {
        var uphNorm = ctx.Targets.Norm(OpsTargetKeys.RoroUph);
        var capacity = ctx.Targets.Norm(OpsTargetKeys.RoroYardCapacity);
        var needBerth = ctx.SeesSummary || ctx.Sees("opr_now_vessels") || ctx.Sees("opr_now_compare");
        var berth = ctx.AsOf is not null && needBerth ? await facts.RoroBerthAsync(ct) : [];
        var nowUph = OpsRules.Productivity(berth.Where(b => b.Moves > 0)
            .Select(b => new ShipWork(b.ShipKey, b.Moves, b.First!.Value, b.Last!.Value)));

        var needStock = ctx.SeesSummary || ctx.Sees("opr_now_occupancy") || ctx.Sees("opr_now_stock_maker");
        var stock = ctx.AsOf is not null && needStock ? await facts.RoroStockAsync(ct) : [];
        double? units = ctx.AsOf is null ? null : stock.Sum(s => s.Count);

        var kpis = ctx.SeesSummary
            ? new List<KpiValueDto> { Kpi(ctx, "now_uph", nowUph, uphNorm), Kpi(ctx, "now_yard_units", units, null) }
            : [];
        var vessels = ctx.Sees("opr_now_vessels") ? Vessels(berth, uphNorm) : null;

        var reports = new List<ReportDto>();
        if (ctx.Sees("opr_now_occupancy"))
            reports.Add(Gauge("opr_now_occupancy", "Tỷ lệ lấp đầy bãi ô tô", "Bãi ô tô",
                units is { } u && capacity is > 0 ? u / capacity.Value * 100 : null,
                [Table("Xe trong bãi", "xe", units), Table("Sức chứa", "xe", capacity)]));
        if (ctx.Sees("opr_now_stock_maker"))
            reports.Add(ReportFactory.Ranked("opr_now_stock_maker", "Tồn bãi theo hãng xe", "Hiện tại · xe", "xe", KpiRegistry.Number, 0,
                stock.GroupBy(s => s.Maker.Length == 0 ? OpsRules.UnknownMaker : s.Maker, StringComparer.OrdinalIgnoreCase)
                    .Select(g => (g.Key, (double)g.Sum(s => s.Count))).ToList()));
        if (ctx.Sees("opr_now_compare"))
        {
            var averages = ctx.AsOf is { } at ? await WorkAveragesAsync(at, roro: true, ct) : null;
            reports.Add(Compare("opr_now_compare", "Năng suất hiện tại và bình quân", "xe/giờ", 1, [nowUph, .. averages ?? Nulls(4)],
                uphNorm, ctx.AsOf));
        }

        return new LiveDto(ctx.Tab, null, null, kpis, vessels, null, reports.Select(ctx.Finish).ToList());
    }

    /// <summary>Tàu ở cầu: DS/LD đã làm, năng suất theo tác nghiệp của tàu, trạng thái so định mức. RoRo: remaining = tổng − DS − LD, không âm.</summary>
    private static List<LiveVesselDto> Vessels(IReadOnlyList<BerthWork> berth, double? norm) => berth
        .GroupBy(b => b.ShipKey, StringComparer.OrdinalIgnoreCase)
        .Select(g =>
        {
            var head = g.First();
            var discharged = g.Where(b => b.JobType == TosRules.Discharge).Sum(b => b.Moves);
            var loaded = g.Where(b => b.JobType == TosRules.Load).Sum(b => b.Moves);
            var work = g.Where(b => b.Moves > 0).Select(b => new ShipWork(b.ShipKey, b.Moves, b.First!.Value, b.Last!.Value)).ToList();
            var productivity = OpsRules.Productivity(work);
            var status = productivity is { } p && norm is { } n ? (Math.Round(p, 1) >= Math.Round(n, 1) ? "ok" : "slow") : "none";
            return new LiveVesselDto(head.ShipKey, head.ShipId, head.Voyage, head.Operator, head.Berth,
                IsoTime.Utc(head.BerthDate is { } bd ? TosRules.ToUtc(bd) : null),
                IsoTime.Utc(work.Count > 0 ? TosRules.ToUtc(work.Max(w => w.Last)) : null),
                discharged, loaded, head.Total, head.Total is { } t ? Math.Max(0, t - discharged - loaded) : null,
                Round(productivity), norm, status, head.DischargePlan, head.LoadPlan,
                IsoTime.Utc(head.Etc is { } etc ? TosRules.ToUtc(etc) : null));
        })
        .OrderByDescending(v => v.BerthDate)
        .ToList();

    /// <summary>Đầu ngày, tuần ISO, tháng, quý, năm chứa <paramref name="asOf"/>, đúng thứ tự <see cref="CompareCategories"/>.</summary>
    private static DateOnly[] Starts(DateTime asOf)
    {
        var day = DateOnly.FromDateTime(asOf);
        return
        [
            day,
            day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
            new DateOnly(day.Year, day.Month, 1),
            new DateOnly(day.Year, (day.Month - 1) / 3 * 3 + 1, 1),
            new DateOnly(day.Year, 1, 1),
        ];
    }

    private async Task<double?[]> GateAveragesAsync(DateTime asOf, CancellationToken ct)
    {
        var totals = await facts.GateTotalsAsync(Starts(asOf).Select(d => d.ToDateTime(TimeOnly.MinValue)).ToList(), asOf, ct);
        return totals.Select(t => t.Trucks > 0 ? t.Seconds / 60.0 / t.Trucks : (double?)null).ToArray();
    }

    /// <summary>Năng suất theo tác nghiệp của tuần, tháng, quý, năm chứa ngày <paramref name="asOf"/>, tới ngày đó.</summary>
    private async Task<double?[]> WorkAveragesAsync(DateTime asOf, bool roro, CancellationToken ct)
    {
        var starts = Starts(asOf);
        var day = starts[0];
        var window = new DateRange(starts.Min(), day);
        var work = roro ? await facts.RoroWorkAsync(window, ct) : await facts.ContainerWorkByDayAsync(window, ct);
        return starts.Skip(1)
            .Select(s => OpsRules.Productivity(OpsRules.ByShip(work.Where(w => w.Day >= s && w.Day <= day))))
            .ToArray();
    }

    private static KpiValueDto Kpi(LiveContext ctx, string code, double? value, double? norm)
    {
        var def = KpiRegistry.Get(code);
        var v = ctx.AsOf is null ? null : value;
        return new KpiValueDto(code, def.Name, def.Unit, def.Format, def.Decimals, def.Direction.ToString(), Round(v), norm, NormLabel,
            null, KpiRegistry.Status(def with { Threshold = norm }, v), [], [], def.Formula, ctx.Tab, ReportingLimits.SourceTos,
            norm is null ? null : "manual");
    }

    private static ReportDto Compare(string id, string title, string unit, int decimals, double?[] values, double? norm, DateTime? asOf) =>
        new(id, title, $"Hiện tại và bình quân · {unit}", "bar", unit, KpiRegistry.Number, decimals, CompareCategories,
            [new SeriesDto("Giá trị", "actual", asOf is null ? Nulls(5) : values.Select(Round).ToList())],
            Thresholds: norm is { } n ? [new ThresholdDto(NormLabel, n, "target")] : null,
            Note: "Bình quân tính từ đầu tuần, tháng, quý, năm tới ngày số liệu.");

    private static ReportDto Gauge(string id, string title, string category, double? pct, IReadOnlyList<SeriesDto> table) =>
        new(id, title, "Hiện tại · %", "gauge", "%", KpiRegistry.Percent, 1, [category],
            [new SeriesDto("Lấp đầy", "actual", [Round(pct)], "%", KpiRegistry.Percent, 1), .. table]);

    private static SeriesDto Table(string name, string unit, double? value) => new(name, "table", [value], unit, KpiRegistry.Number, 0);

    private static double?[] Nulls(int n) => new double?[n];

    private static double? Round(double? v) => v is null ? null : Math.Round(v.Value, 4);
}
