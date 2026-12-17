namespace DvpDashboard.Api.Kpi;

public enum Direction { HigherBetter, LowerBetter, Neutral }

public enum TargetKind { None, Plan, Fixed }

/// <summary>
/// Định nghĩa 1 KPI — nguồn duy nhất cho tên, đơn vị, công thức, chiều tốt và ngưỡng.
/// Status: so với mục tiêu (kế hoạch hoặc chỉ tiêu cố định). Đạt mục tiêu = tốt;
/// lệch trong biên <see cref="Tolerance"/> (hoặc tới <see cref="WarnBound"/> nếu có) = cảnh báo; vượt nữa = nghiêm trọng.
/// </summary>
public sealed record KpiDefinition(
    string Code,
    string Name,
    string Unit,
    string Format,
    int Decimals,
    Direction Direction,
    TargetKind TargetKind,
    string Formula,
    double? FixedTarget = null,
    double Tolerance = 0.05,
    double? WarnBound = null)
{
    public string TargetLabel => TargetKind == TargetKind.Fixed ? "Chỉ tiêu" : "Kế hoạch";
}

public static class KpiRegistry
{
    public const string Number = "number";
    public const string Percent = "percent";
    public const string Currency = "currency";

    public static readonly IReadOnlyList<KpiDefinition> All =
    [
        // Sản lượng
        new("teu", "Sản lượng thông qua", "TEU", Number, 0, Direction.HigherBetter, TargetKind.Plan,
            "Tổng TEU dỡ và xếp ở cầu tàu (không tính đảo chuyển) của các chuyến có kỳ ghi nhận trong kỳ; cont 20' = 1 TEU, 40' và 45' = 2 TEU. Nguồn TOS."),
        new("vessel_calls", "Lượt tàu", "lượt", Number, 0, Direction.HigherBetter, TargetKind.Plan,
            "Số chuyến tàu có dỡ hoặc xếp container, theo kỳ ghi nhận của chuyến. Nguồn TOS."),
        new("boxes", "Số container", "cont", Number, 0, Direction.Neutral, TargetKind.None,
            "Tổng số container dỡ và xếp trong kỳ (theo kỳ ghi nhận). Nguồn TOS."),
        new("teu_per_call", "TEU bình quân/lượt tàu", "TEU/lượt", Number, 0, Direction.HigherBetter, TargetKind.None,
            "Sản lượng TEU ÷ số lượt tàu."),
        new("empty_ratio", "Tỷ lệ container rỗng", "%", Percent, 1, Direction.LowerBetter, TargetKind.Fixed,
            "TEU container rỗng ÷ tổng TEU dỡ và xếp × 100. Nguồn TOS.", FixedTarget: 25, Tolerance: 0.08),

        // Hiệu suất khai thác
        new("gcr", "Năng suất cẩu bờ", "moves/giờ", Number, 1, Direction.HigherBetter, TargetKind.Fixed,
            "Tổng moves của cẩu bờ ÷ tổng giờ làm việc của cẩu (Gross Crane Rate).", FixedTarget: 26),
        new("bph", "Năng suất giải phóng tàu", "moves/giờ", Number, 1, Direction.HigherBetter, TargetKind.Fixed,
            "Tổng moves của tàu ÷ tổng giờ tàu nằm cầu (Berth Productivity).", FixedTarget: 48),
        new("port_stay", "Thời gian tàu ở cảng", "giờ", Number, 1, Direction.LowerBetter, TargetKind.Fixed,
            "Bình quân (chờ cầu + làm hàng tại cầu + thủ tục, hoa tiêu) mỗi lượt tàu.", FixedTarget: 20, Tolerance: 0.10),
        new("berth_occupancy", "Chiếm dụng cầu bến", "%", Percent, 1, Direction.LowerBetter, TargetKind.Fixed,
            "Tổng giờ tàu nằm cầu ÷ (số cầu × 24 giờ × số ngày) × 100. Trên 70% tàu bắt đầu phải chờ cầu.",
            FixedTarget: 70, WarnBound: 80),
        new("yard_occupancy", "Chiếm dụng bãi", "%", Percent, 1, Direction.LowerBetter, TargetKind.Fixed,
            "TEU đang lưu bãi ÷ sức chứa bãi × 100, bình quân các ngày. Trên 85% năng suất khai thác bãi giảm rõ.",
            FixedTarget: 70, WarnBound: 85),
        new("dwell_time", "Thời gian lưu bãi", "ngày", Number, 1, Direction.LowerBetter, TargetKind.Fixed,
            "Số ngày bình quân container nằm tại bãi, từ lúc hạ bãi tới lúc rời cảng.", FixedTarget: 4.5, Tolerance: 0.10),
        new("truck_turnaround", "Thời gian xe qua cảng", "phút", Number, 0, Direction.LowerBetter, TargetKind.Fixed,
            "Thời gian bình quân từ lúc xe vào cổng tới lúc ra cổng, gia quyền theo số lượt xe.", FixedTarget: 50, Tolerance: 0.10),
        new("equipment_availability", "Sẵn sàng thiết bị", "%", Percent, 1, Direction.HigherBetter, TargetKind.Fixed,
            "Giờ thiết bị sẵn sàng hoạt động ÷ tổng giờ × 100, gia quyền theo số thiết bị.", FixedTarget: 93, WarnBound: 90),

        // Nhân sự & lương (tổng hợp)
        new("headcount", "Tổng lao động", "người", Number, 0, Direction.Neutral, TargetKind.Plan,
            "Số lao động bình quân các tháng trong kỳ."),
        new("payroll", "Quỹ lương", "VND", Currency, 1, Direction.Neutral, TargetKind.Plan,
            "Tổng lương cơ bản + lương khoán sản lượng + tăng ca + phụ cấp trong kỳ (chưa gồm bảo hiểm)."),
        new("avg_income", "Thu nhập bình quân", "VND/người/tháng", Currency, 1, Direction.Neutral, TargetKind.None,
            "Quỹ lương ÷ tổng (số lao động × số tháng)."),
        new("payroll_per_teu", "Chi phí lương/TEU", "VND/TEU", Currency, 0, Direction.LowerBetter, TargetKind.Plan,
            "Quỹ lương ÷ sản lượng TEU."),
        new("teu_per_worker", "Năng suất lao động", "TEU/người", Number, 1, Direction.HigherBetter, TargetKind.Plan,
            "Sản lượng TEU ÷ số lao động bình quân."),
        new("overtime_hours", "Giờ tăng ca", "giờ", Number, 0, Direction.LowerBetter, TargetKind.Plan,
            "Tổng giờ làm thêm của toàn bộ lao động trong kỳ.", Tolerance: 0.10),

        // Tài chính
        new("revenue", "Doanh thu", "VND", Currency, 1, Direction.HigherBetter, TargetKind.Plan,
            "Xếp dỡ tàu + nâng hạ tại bãi + lưu bãi + dịch vụ khác."),
        new("cost", "Chi phí", "VND", Currency, 1, Direction.LowerBetter, TargetKind.Plan,
            "Nhân công (gồm bảo hiểm) + khấu hao + nhiên liệu & điện + thuê hạ tầng + sửa chữa + chi phí khác."),
        new("profit", "Lợi nhuận trước thuế", "VND", Currency, 1, Direction.HigherBetter, TargetKind.Plan,
            "Doanh thu − chi phí.", Tolerance: 0.08),
        new("margin", "Biên lợi nhuận", "%", Percent, 1, Direction.HigherBetter, TargetKind.Plan,
            "Lợi nhuận trước thuế ÷ doanh thu × 100."),
        new("revenue_per_teu", "Doanh thu/TEU", "VND/TEU", Currency, 0, Direction.HigherBetter, TargetKind.Plan,
            "Doanh thu ÷ sản lượng TEU."),
        new("cost_per_teu", "Chi phí/TEU", "VND/TEU", Currency, 0, Direction.LowerBetter, TargetKind.Plan,
            "Chi phí ÷ sản lượng TEU."),
    ];

    private static readonly Dictionary<string, KpiDefinition> ByCode = All.ToDictionary(k => k.Code);

    public static KpiDefinition Get(string code) => ByCode[code];

    /// <summary>
    /// Chênh lệch nhỏ hơn ngưỡng này (tính bằng % mục tiêu) thì coi như đạt.
    /// Frontend dùng cùng ngưỡng cho mũi tên chênh lệch, xem MET_THRESHOLD_PCT trong kpi-tile.ts.
    /// </summary>
    public const double MetThresholdPct = 0.05;

    public static string Status(KpiDefinition def, double? value, double? target)
    {
        if (value is null || target is null || def.Direction == Direction.Neutral) return "none";
        // So sánh trên số đã làm tròn như khi hiển thị: tránh "26,0 vs chỉ tiêu 26" mà vẫn báo cảnh báo.
        var v = Math.Round(value.Value, def.Decimals);
        var t = Math.Round(target.Value, def.Decimals);
        // Số tiền hiển thị theo tỷ hoặc triệu, nên chỉ làm tròn theo Decimals là chưa đủ.
        // Chênh vài triệu trên 44 tỷ vẫn phải tính là đạt.
        if (t != 0 && Math.Abs(v - t) / Math.Abs(t) * 100 < MetThresholdPct) return "good";
        return def.Direction == Direction.HigherBetter
            ? v >= t ? "good" : v >= (def.WarnBound ?? t * (1 - def.Tolerance)) ? "warning" : "critical"
            : v <= t ? "good" : v <= (def.WarnBound ?? t * (1 + def.Tolerance)) ? "warning" : "critical";
    }
}
