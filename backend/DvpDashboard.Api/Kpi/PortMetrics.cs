using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Data.Tos;

namespace DvpDashboard.Api.Kpi;

/// <summary>
/// Tính giá trị của mọi KPI trên 1 khoảng ngày bất kỳ, trong phạm vi quyền của 1 người xem, từ số TOS đã đồng bộ (contract v1.6).
/// Tạo mới cho từng request trên số liệu đã nạp cho kỳ đó (<see cref="PortSnapshot"/>). Định nghĩa từng số: contract mục 12.2.
/// </summary>
public sealed class PortMetrics(PortSnapshot data, AccessScope scope)
{
    public const string SourceTos = "tos";

    public DateOnly DataStart => data.DataStart;
    public DateOnly ReportingEnd => data.ReportingEnd;

    /// <summary>
    /// Số của khoảng này có đủ chưa (contract v1.6 mục 8, "Độ phủ"): các lần đồng bộ thành công phải phủ liền từ đầu tháng liền trước
    /// tới cuối khoảng (cắt ở <see cref="ReportingEnd"/>). Chưa thì số là "chưa có" (null), không phải 0.
    /// </summary>
    public bool Covers(DateRange r) =>
        r.Start <= ReportingEnd
        && data.Coverage.Covers(new DateRange(TosRules.CoverageStart(r.Start), r.End > ReportingEnd ? ReportingEnd : r.End));

    /// <summary>Container dỡ/xếp (sản lượng thông qua) có kỳ ghi nhận trong khoảng.</summary>
    public IEnumerable<ContainerFact> Containers(DateRange r) => In(data.Containers, r, c => c.Month).Where(c => c.IsThroughput);

    /// <summary>Container dỡ/xếp theo ngày tác nghiệp (lịch theo ngày), không theo kỳ ghi nhận.</summary>
    public IEnumerable<ContainerFact> ContainersByWorkDate(DateRange r) =>
        In(data.Containers, r, c => c.WorkDate).Where(c => c.IsThroughput);

    /// <summary>RoRo có kỳ ghi nhận trong khoảng.</summary>
    public IEnumerable<RoroFact> Roro(DateRange r) => In(data.Roro, r, x => x.Month);

    /// <summary>Chuyến có kỳ ghi nhận trong khoảng và hợp lệ cho số thời gian (<see cref="TosRules.BerthHours"/>).</summary>
    public IEnumerable<VesselFact> TimedCalls(DateRange r) => In(data.Vessels, r, v => v.Month).Where(v => v.BerthHours is not null);

    public double? Value(string code, DateRange r)
    {
        if (!Covers(r)) return null;
        return code switch
        {
            "teu" => Teu(r),
            "vessel_calls" => Calls(r),
            "boxes" => Containers(r).Sum(c => c.Boxes),
            "teu_per_call" => Div(Teu(r), Calls(r)),
            "empty_ratio" => Pct(Containers(r).Where(c => c.IsEmpty).Sum(c => c.Teu), Teu(r)),
            "bph" => Bph(r),
            "port_stay" => Avg(TimedCalls(r).Where(v => v.WaitHours is not null).Select(v => v.WaitHours!.Value + v.BerthHours!.Value)),
            "berth_occupancy" => BerthOccupancy(r),
            "dwell_time" => Div(In(data.Dwell, r, d => d.Day).Sum(d => d.Days), In(data.Dwell, r, d => d.Day).Sum(d => d.Containers)),
            "truck_turnaround" => Div(In(data.Gates, r, g => g.Day).Sum(g => g.Minutes), In(data.Gates, r, g => g.Day).Sum(g => g.Trucks)),
            "revenue" => Revenue(r),
            "revenue_per_teu" => Div(Revenue(r), Teu(r)),
            "headcount" => Headcount(r),
            "teu_per_worker" => Headcount(r) is { } people ? Div(Teu(r), people) : null,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "KPI không tồn tại"),
        };
    }

    /// <summary>Phần "Chờ cầu" và "Làm hàng tại cầu" của thời gian tàu ở cảng, bình quân trên cùng tập chuyến với <c>port_stay</c>.</summary>
    public (double? Wait, double? AtBerth) VesselTime(DateRange r)
    {
        if (!Covers(r)) return (null, null);
        var calls = TimedCalls(r).Where(v => v.WaitHours is not null).ToList();
        return (Avg(calls.Select(v => v.WaitHours!.Value)), Avg(calls.Select(v => v.BerthHours!.Value)));
    }

    private double Teu(DateRange r) => Containers(r).Sum(c => c.Teu);

    private int Calls(DateRange r) => Containers(r).Select(c => c.ShipKey).Where(k => k.Length > 0).Distinct().Count();

    private double Revenue(DateRange r) => In(data.Revenue, r, x => x.Day).Sum(x => x.Amount);

    /// <summary>Chỉ chuyến có nâng hạ container: tàu chỉ chở RoRo kéo năng suất container về 0.</summary>
    private double? Bph(DateRange r)
    {
        var calls = TimedCalls(r).Where(v => v.Moves > 0).ToList();
        return Div(calls.Sum(v => v.Moves), calls.Sum(v => v.BerthHours!.Value));
    }

    /// <summary>Giờ nằm cầu cắt theo khoảng ngày (giờ TOS), không theo kỳ ghi nhận: tàu nằm cầu qua đêm 31/10 chia giờ cho 2 tháng.</summary>
    private double? BerthOccupancy(DateRange r)
    {
        var range = data.Within(r);
        var end = range.End > ReportingEnd ? ReportingEnd : range.End;
        var from = range.Start.ToDateTime(TimeOnly.MinValue);
        var to = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var hours = data.Vessels
            .Where(v => v.BerthHours is not null && v.Berth is { } berth && TosRules.DvpBerths.Contains(berth))
            .Sum(v => Overlap(v.BerthDate!.Value, v.Atd!.Value, from, to));
        return Pct(hours, TosRules.DvpBerths.Count * (to - from).TotalHours);
    }

    private static double Overlap(DateTime start, DateTime end, DateTime from, DateTime to)
    {
        var s = start > from ? start : from;
        var e = end < to ? end : to;
        return e > s ? (e - s).TotalHours : 0;
    }

    /// <summary>
    /// Bình quân số người có chấm công của các tháng thuộc khoảng; tháng đã đồng bộ mà TOS không có dòng nào tính là 0 người.
    /// Người xem không được xem mọi phòng thì null: chấm công TOS không có phòng ban (contract v1.6 mục 8).
    /// </summary>
    private double? Headcount(DateRange r)
    {
        if (scope.Workforce != WorkforceScope.All) return null;
        var range = data.Within(r);
        var byMonth = data.Staff.ToDictionary(s => s.Month, s => s.Headcount);
        var months = range.MonthStarts().ToList();
        return months.Count == 0 ? null : months.Average(m => (double)byMonth.GetValueOrDefault(m));
    }

    /// <summary>Kiểm khoảng ngay khi gọi (không đợi lúc duyệt), rồi lọc theo ngày/tháng.</summary>
    private IEnumerable<T> In<T>(IReadOnlyList<T> rows, DateRange r, Func<T, DateOnly> date)
    {
        var range = data.Within(r);
        return rows.Where(x => range.Contains(date(x)));
    }

    /// <summary>
    /// Chia an toàn: mẫu số bằng 0 hoặc kết quả không hữu hạn thì trả null.
    /// Tháng không có tàu, không có xe, 0 người... NaN hay ∞ lọt vào JSON sẽ làm hỏng cả tab (500).
    /// </summary>
    public static double? Div(double a, double b) => b == 0 || !double.IsFinite(a / b) ? null : a / b;
    public static double? Pct(double a, double b) => Div(a, b) * 100;

    private static double? Avg(IEnumerable<double> xs)
    {
        var list = xs.ToList();
        return list.Count == 0 ? null : list.Average();
    }
}
