using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;

namespace DvpDashboard.Api.Data.Mock;

/// <summary>
/// Dữ liệu mô phỏng cho 1 cảng container cỡ vừa (~650K TEU/năm). Không phải số liệu thật.
/// Mọi chỉ số sinh từ cùng một mô hình (lượt tàu → moves → TEU → doanh thu, lương khoán...)
/// nên đối soát được với nhau. Kế hoạch = cùng mô hình chạy ở chế độ không nhiễu, không sự kiện.
/// Là nguồn seed cho DB số liệu cảng và bản đối chứng trong test; API mặc định đọc DB.
/// </summary>
public sealed class MockPortDataSource : IPortDataSource
{
    private const int Seed = 2026;
    private const double BaseTeuPerDay2025 = 650_000 / 365.0;
    private const double AvgTeuPerCall = 900;
    private const double TeuGrowthPerYear = 0.08;

    private static readonly DateOnly Start = new(2024, 1, 1);
    private static readonly DateOnly ActualEnd = new(2026, 11, 30);
    private static readonly DateOnly PlanEnd = new(2026, 12, 31);
    private static readonly DateOnly GrowthBase = new(2025, 1, 1);

    // Hệ số mùa vụ theo tháng (T2 = Tết).
    private static readonly double[] Season = [1.02, 0.80, 0.97, 1.00, 1.01, 0.99, 1.02, 1.04, 1.03, 1.05, 1.07, 1.09];

    private static readonly string[] Berths = ["Cầu 1", "Cầu 2"];

    private static readonly (string Name, double Weight)[] Lines =
    [
        ("Sao Biển Lines", 22), ("Bạch Đằng Shipping", 18), ("Hải Âu Express", 14), ("Đông Hải Container", 12),
        ("Hòn Dấu Line", 10), ("Cát Hải Marine", 9), ("Ocean Lotus", 8), ("Red River Lines", 7),
    ];

    private static readonly (string Name, double BaseGcr)[] Cranes =
    [
        ("QC01", 28.0), ("QC02", 27.2), ("QC03", 26.5), ("QC04", 26.0), ("QC05", 25.4), ("QC06", 24.6),
    ];

    private static readonly (string Name, double Capacity, double BaseOccupancy)[] YardBlocks =
    [
        ("Khu A – Hàng xuất", 3200, 0.72), ("Khu B – Hàng nhập", 3000, 0.66), ("Khu C – Hàng nhập", 2800, 0.62),
        ("Khu D – Hàng xuất", 2600, 0.58), ("Khu E – Cont lạnh", 2400, 0.55), ("Khu F – Cont rỗng", 2000, 0.50),
    ];

    private static readonly (string Name, int Units2025, double BaseAvailability)[] EquipmentTypes =
    [
        ("Cẩu bờ STS", 6, 96.5), ("Cẩu khung RTG", 14, 93.0), ("Xe nâng Reach Stacker", 6, 91.5), ("Xe đầu kéo", 40, 94.5),
    ];

    // Mã, tên, lao động cơ sở, lương cơ bản BQ (triệu), phụ cấp BQ (triệu), tỷ trọng lương khoán, giờ tăng ca cơ sở/người.
    private static readonly (string Code, string Name, int Headcount, double Basic, double Allowance, double OutputShare, double OtHours)[] DepartmentModel =
    [
        ("KTCT", "Khai thác cầu tàu", 255, 7.6, 2.4, 0.45, 20), ("KTB", "Khai thác bãi", 175, 7.2, 2.2, 0.30, 18),
        ("CG", "Cơ giới", 195, 8.1, 2.3, 0.25, 16), ("TVCT", "Thương vụ – Chứng từ", 70, 8.6, 1.2, 0, 8),
        ("KTVT", "Kỹ thuật – Vật tư", 62, 9.2, 1.6, 0, 10), ("ANC", "An ninh – Cổng", 72, 6.6, 1.8, 0, 12),
        ("TCKT", "Tài chính – Kế toán", 26, 10.4, 1.2, 0, 6), ("HCNS", "Hành chính – Nhân sự", 38, 8.4, 1.1, 0, 5),
    ];

    private static readonly IReadOnlyList<Department> DepartmentList = DepartmentModel.Select(d => new Department(d.Code, d.Name)).ToList();

    public DateOnly DataStart => Start;
    public DateOnly DataEnd => ActualEnd;
    public int BerthCount => Berths.Length;
    public static IReadOnlyList<string> BerthNames => Berths;
    public IReadOnlyList<Department> Departments => DepartmentList;

    public IReadOnlyList<VesselCall> VesselCalls { get; }
    public IReadOnlyList<CraneShift> CraneShifts { get; }
    public IReadOnlyList<YardDay> YardDays { get; }
    public IReadOnlyList<GateDay> GateDays { get; }
    public IReadOnlyList<EquipmentMonth> Equipment { get; }
    public IReadOnlyList<WorkforceMonth> Workforce { get; }
    public IReadOnlyList<FinanceMonth> Finance { get; }
    public IReadOnlyList<PlanMonth> Plans { get; }

    public Task<IReadOnlyList<VesselCall>> GetVesselCallsAsync(DateRange range, CancellationToken ct = default) =>
        In(VesselCalls, c => range.Contains(c.Date));
    public Task<IReadOnlyList<CraneShift>> GetCraneShiftsAsync(DateRange range, CancellationToken ct = default) =>
        In(CraneShifts, s => range.Contains(s.Date));
    public Task<IReadOnlyList<YardDay>> GetYardDaysAsync(DateRange range, CancellationToken ct = default) =>
        In(YardDays, y => range.Contains(y.Date));
    public Task<IReadOnlyList<GateDay>> GetGateDaysAsync(DateRange range, CancellationToken ct = default) =>
        In(GateDays, g => range.Contains(g.Date));
    public Task<IReadOnlyList<EquipmentMonth>> GetEquipmentAsync(DateRange range, CancellationToken ct = default) =>
        In(Equipment, e => range.Contains(e.Month));
    public Task<IReadOnlyList<WorkforceMonth>> GetWorkforceAsync(DateRange range, AccessScope scope, CancellationToken ct = default) =>
        scope.Workforce switch
        {
            WorkforceScope.All => In(Workforce, w => range.Contains(w.Month)),
            WorkforceScope.Own => In(Workforce, w => range.Contains(w.Month) && w.DepartmentCode == scope.DepartmentCode),
            _ => Task.FromResult<IReadOnlyList<WorkforceMonth>>([]),
        };
    public Task<IReadOnlyList<FinanceMonth>> GetFinanceAsync(DateRange range, CancellationToken ct = default) =>
        In(Finance, f => range.Contains(f.Month));
    public Task<IReadOnlyList<PlanMonth>> GetPlansAsync(DateRange range, CancellationToken ct = default) =>
        In(Plans, p => range.Contains(p.Month));

    private static Task<IReadOnlyList<T>> In<T>(IReadOnlyList<T> rows, Func<T, bool> predicate) =>
        Task.FromResult<IReadOnlyList<T>>(rows.Where(predicate).ToList());

    public MockPortDataSource()
    {
        var actual = Generate(new Sampler(Seed, deterministic: false), ActualEnd);
        VesselCalls = actual.Calls;
        CraneShifts = actual.Shifts;
        YardDays = actual.Yard;
        GateDays = actual.Gates;
        Equipment = actual.Equipment;
        Workforce = actual.Workforce;
        Finance = actual.Finance;

        var baseline = Generate(new Sampler(Seed, deterministic: true), PlanEnd);
        Plans = BuildPlans(baseline);
    }

    private sealed class Dataset
    {
        public List<VesselCall> Calls { get; } = [];
        public List<CraneShift> Shifts { get; } = [];
        public List<YardDay> Yard { get; } = [];
        public List<GateDay> Gates { get; } = [];
        public List<EquipmentMonth> Equipment { get; } = [];
        public List<WorkforceMonth> Workforce { get; } = [];
        public List<FinanceMonth> Finance { get; } = [];
    }

    private static double YearsSinceBase(DateOnly d) => (d.DayNumber - GrowthBase.DayNumber) / 365.0;

    /// <summary>Sự kiện bất thường chỉ có ở số thực hiện (kế hoạch không lường trước).</summary>
    private static bool IsNov2026(DateOnly d) => d.Year == 2026 && d.Month == 11;

    private static double DemandBoost(DateOnly d, bool events) =>
        events && d.Year == 2026 && d.Month >= 10 ? 1.05 : 1.0;

    private static Dataset Generate(Sampler s, DateOnly end)
    {
        var events = !s.Deterministic;
        var ds = new Dataset();

        for (var month = Start; month <= end; month = month.AddMonths(1))
        {
            var monthEnd = month.AddMonths(1).AddDays(-1);
            var monthMoves = 0;
            var monthTrucks = 0;
            var monthYardTeuDays = 0.0;

            for (var d = month; d <= monthEnd; d = d.AddDays(1))
            {
                var dayMoves = GenerateDay(s, d, events, ds, out var dayBoxes);
                monthMoves += dayMoves;

                var occupancy = GenerateYard(s, d, events, ds);
                monthYardTeuDays += occupancy.UsedTeu;

                var trucks = (int)Math.Round(dayBoxes * s.Normal(0.93, 0.03));
                monthTrucks += trucks;
                ds.Gates.Add(new GateDay(
                    d,
                    trucks,
                    Math.Max(25, s.Normal(44 + 60 * Math.Max(0, occupancy.Ratio - 0.62), 3)),
                    Math.Max(2, s.Normal(3.9 + 4 * Math.Max(0, occupancy.Ratio - 0.62), 0.2))));
            }

            GenerateEquipment(s, month, events, ds);
            var payroll = GenerateWorkforce(s, month, monthMoves, events, ds);
            GenerateFinance(s, month, monthMoves, monthTrucks, monthYardTeuDays, payroll, events, ds);
        }

        return ds;
    }

    private static int GenerateDay(Sampler s, DateOnly d, bool events, Dataset ds, out int dayBoxes)
    {
        var season = Season[d.Month - 1];
        var weekday = d.DayOfWeek switch { DayOfWeek.Sunday => 0.86, DayOfWeek.Saturday => 0.95, _ => 1.04 };
        var expected = BaseTeuPerDay2025 * Math.Pow(1 + TeuGrowthPerYear, YearsSinceBase(d)) * season * weekday * DemandBoost(d, events);
        var dayTeu = Math.Max(200, s.Normal(expected, expected * 0.07));

        var callCount = s.Deterministic
            ? Math.Max(1, (int)Math.Round(dayTeu / AvgTeuPerCall))
            : Math.Max(1, (int)Math.Round(s.Normal(dayTeu / AvgTeuPerCall, 0.6)));
        var weights = Enumerable.Range(0, callCount).Select(_ => Math.Max(0.4, s.Normal(1, 0.35))).ToArray();
        var weightSum = weights.Sum();
        var congestion = Math.Max(0, season * DemandBoost(d, events) - 1.0);
        var gcrTrend = 0.6 * YearsSinceBase(d);

        var dayMoves = 0;
        dayBoxes = 0;
        foreach (var w in weights)
        {
            var teu = dayTeu * w / weightSum;
            var share40 = s.Normal(0.58, 0.03);
            var boxes40 = (int)Math.Round(teu * share40 / (1 + share40));
            var boxes20 = Math.Max(0, (int)Math.Round(teu - 2 * boxes40));
            var boxes = boxes20 + boxes40;
            var callTeu = boxes20 + 2.0 * boxes40;
            var moves = (int)Math.Round(boxes * 1.03);
            var craneCount = callTeu > 1100 ? 3 : 2;

            var maxCraneHours = 0.0;
            foreach (var (crane, share) in PickCranes(s, craneCount, moves))
            {
                var gcr = Cranes[crane].BaseGcr + gcrTrend;
                if (events && IsNov2026(d) && Cranes[crane].Name == "QC06") gcr -= 4.5; // sự cố cẩu QC06
                gcr = Math.Clamp(s.Normal(gcr, 1.8), 15, 36);
                var hours = share / gcr;
                maxCraneHours = Math.Max(maxCraneHours, hours);
                ds.Shifts.Add(new CraneShift(d, Cranes[crane].Name, share, hours));
            }

            var exportShare = s.Normal(0.46, 0.02);
            var domesticShare = s.Normal(0.10, 0.015);
            ds.Calls.Add(new VesselCall(
                d,
                Lines[s.Pick(Lines.Select(l => l.Weight).ToArray())].Name,
                Berths[s.Pick([1, 1])],
                craneCount,
                boxes20,
                boxes40,
                moves,
                callTeu * exportShare,
                callTeu * (1 - exportShare - domesticShare),
                callTeu * domesticShare,
                callTeu * Math.Clamp(s.Normal(0.24, 0.02), 0.1, 0.4),
                s.Exponential(2.0 + 10 * congestion),
                maxCraneHours + Math.Max(0.5, s.Normal(1.6, 0.3)),
                Math.Max(1, s.Normal(3.0, 0.5))));

            dayMoves += moves;
            dayBoxes += boxes;
        }

        return dayMoves;
    }

    private static IEnumerable<(int Crane, int Moves)> PickCranes(Sampler s, int count, int moves)
    {
        var picked = new List<int>(count);
        for (var guard = 0; picked.Count < count && guard < 50; guard++)
        {
            var c = s.Pick([1, 1, 1, 1, 1, 1]);
            if (!picked.Contains(c)) picked.Add(c);
        }
        for (var c = 0; picked.Count < count; c++)
            if (!picked.Contains(c)) picked.Add(c);

        var baseShare = moves / count;
        for (var i = 0; i < picked.Count; i++)
            yield return (picked[i], baseShare + (i == 0 ? moves - baseShare * count : 0));
    }

    private static (double UsedTeu, double Ratio) GenerateYard(Sampler s, DateOnly d, bool events, Dataset ds)
    {
        var pressure = 0.35 * (Season[d.Month - 1] * DemandBoost(d, events) - 1) + 0.03 * YearsSinceBase(d);
        double used = 0, capacity = 0;
        foreach (var (name, cap, baseOcc) in YardBlocks)
        {
            var occ = baseOcc + pressure + s.Normal(0, 0.03);
            if (events && IsNov2026(d) && name.StartsWith("Khu A")) occ += 0.06; // dồn hàng xuất cuối năm
            occ = Math.Clamp(occ, 0.2, 0.97);
            ds.Yard.Add(new YardDay(d, name, cap, cap * occ));
            used += cap * occ;
            capacity += cap;
        }
        return (used, used / capacity);
    }

    private static void GenerateEquipment(Sampler s, DateOnly month, bool events, Dataset ds)
    {
        foreach (var (name, units2025, baseAvailability) in EquipmentTypes)
        {
            var units = name == "Cẩu khung RTG" && month.Year >= 2026 ? units2025 + 2 : units2025;
            var availability = s.Normal(baseAvailability, 1.0);
            if (events && IsNov2026(month) && name == "Cẩu bờ STS") availability -= 4.5;
            ds.Equipment.Add(new EquipmentMonth(month, name, units, Math.Clamp(availability, 70, 99.5)));
        }
    }

    private static double GenerateWorkforce(Sampler s, DateOnly month, int monthMoves, bool events, Dataset ds)
    {
        var payScale = month.Year switch { 2024 => 0.95, 2025 => 1.0, _ => 1.06 };
        var load = Math.Pow(Season[month.Month - 1] * DemandBoost(month, events), 3);
        var outputPool = monthMoves * 110_000.0;
        var total = 0.0;

        foreach (var dept in DepartmentModel)
        {
            var headcount = (int)Math.Round(dept.Headcount * (1 + 0.02 * YearsSinceBase(month)) + s.Normal(0, 1.5));
            var basic = headcount * dept.Basic * 1e6 * payScale;
            var otHours = headcount * dept.OtHours * load * s.Normal(1, 0.05);
            var otPay = otHours * dept.Basic * 1e6 * payScale / 208 * 1.5;
            var allowance = headcount * dept.Allowance * 1e6;
            var output = outputPool * dept.OutputShare;
            var row = new WorkforceMonth(month, dept.Code, dept.Name, headcount, basic, output, otPay, allowance, otHours);
            ds.Workforce.Add(row);
            total += row.TotalPay;
        }

        return total;
    }

    private static void GenerateFinance(Sampler s, DateOnly month, int moves, int trucks, double yardTeuDays, double payroll, bool events, Dataset ds)
    {
        var tariff = month.Year switch { 2024 => 1_000_000.0, 2025 => 1_030_000.0, _ => 1_060_000.0 };
        var stevedoring = moves * tariff * s.Normal(1, 0.01);
        var storage = yardTeuDays * 0.4 * 30_000;
        var liftOnOff = trucks * 400_000.0;
        var other = (stevedoring + storage + liftOnOff) * s.Normal(0.06, 0.005);

        var repair = s.Normal(2.2e9, 0.25e9) * (events && IsNov2026(month) ? 1.9 : 1.0);
        var depreciation = month.Year switch { 2024 => 7.2e9, 2025 => 7.4e9, _ => 8.1e9 };

        ds.Finance.Add(new FinanceMonth(
            month,
            new Dictionary<string, double>
            {
                ["Xếp dỡ tàu"] = stevedoring,
                ["Nâng hạ tại bãi"] = liftOnOff,
                ["Lưu bãi"] = storage,
                ["Dịch vụ khác"] = other,
            },
            new Dictionary<string, double>
            {
                ["Nhân công"] = payroll * 1.22,
                ["Khấu hao"] = depreciation,
                ["Nhiên liệu & điện"] = moves * s.Normal(155_000, 5_000) * (month.Year >= 2026 ? 1.04 : 1.0),
                ["Thuê hạ tầng & quản lý"] = 4.1e9 * s.Normal(1, 0.02),
                ["Sửa chữa, bảo dưỡng"] = repair,
                ["Chi phí khác"] = s.Normal(1.4e9, 0.2e9),
            }));
    }

    private static List<PlanMonth> BuildPlans(Dataset baseline)
    {
        // Kế hoạch = kỳ vọng của mô hình (không nhiễu, không sự kiện bất thường).
        // Lượt tàu lấy theo TEU ÷ TEU/lượt kỳ vọng: số lượt deterministic bị làm tròn theo ngày nên lệch.
        return baseline.Finance.Select(f =>
        {
            var teu = baseline.Calls.Where(c => c.Date.Year == f.Month.Year && c.Date.Month == f.Month.Month).Sum(c => c.Teu);
            var workforce = baseline.Workforce.Where(w => w.Month == f.Month).ToList();
            return new PlanMonth(
                f.Month,
                teu,
                teu / AvgTeuPerCall,
                f.TotalRevenue,
                f.TotalCost,
                workforce.Sum(w => w.TotalPay),
                workforce.Sum(w => w.Headcount),
                workforce.Sum(w => w.OvertimeHours));
        }).ToList();
    }
}
