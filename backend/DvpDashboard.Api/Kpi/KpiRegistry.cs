namespace DvpDashboard.Api.Kpi;

public enum Direction { HigherBetter, LowerBetter, Neutral }

/// <summary>
/// Định nghĩa 1 KPI — nguồn duy nhất cho tên, đơn vị, công thức, chiều tốt và ngưỡng. Mọi số lấy từ TOS (contract v1.6).
/// TOS không có kế hoạch, nên chỉ KPI có ngưỡng cố định có cơ sở mới có <see cref="Threshold"/> và được đánh giá:
/// đạt ngưỡng = tốt; lệch trong biên <see cref="Tolerance"/> (hoặc tới <see cref="WarnBound"/> nếu có) = cảnh báo; vượt nữa = nghiêm trọng.
/// </summary>
public sealed record KpiDefinition(
    string Code,
    string Name,
    string Unit,
    string Format,
    int Decimals,
    Direction Direction,
    string Formula,
    double? Threshold = null,
    double Tolerance = 0.05,
    double? WarnBound = null)
{
    public const string TargetLabel = "Ngưỡng";
}

public static class KpiRegistry
{
    public const string Number = "number";
    public const string Percent = "percent";
    public const string Currency = "currency";

    /// <summary>Định nghĩa chi tiết từng số ở contract mục 12.2 và <see cref="Data.Tos.TosRules"/>; chuỗi công thức ở đây hiện cho người xem.</summary>
    public static readonly IReadOnlyList<KpiDefinition> All =
    [
        // Sản lượng
        new("teu", "Sản lượng thông qua", "TEU", Number, 0, Direction.HigherBetter,
            "Tổng TEU dỡ và xếp ở cầu tàu (không tính đảo chuyển) của các chuyến có kỳ ghi nhận trong kỳ; cont 20' = 1 TEU, 40' và 45' = 2 TEU. Nguồn TOS."),
        new("vessel_calls", "Lượt tàu", "lượt", Number, 0, Direction.HigherBetter,
            "Số chuyến tàu có dỡ hoặc xếp container, theo kỳ ghi nhận của chuyến. Nguồn TOS."),
        new("boxes", "Số container", "cont", Number, 0, Direction.Neutral,
            "Tổng số container dỡ và xếp trong kỳ (theo kỳ ghi nhận). Nguồn TOS."),
        new("teu_per_call", "TEU bình quân/lượt tàu", "TEU/lượt", Number, 0, Direction.HigherBetter,
            "Sản lượng TEU ÷ số lượt tàu."),
        // Ngưỡng 25%: ví dụ ngưỡng có cơ sở trong yêu cầu phase 2b; cần phòng Khai thác xác nhận con số.
        new("empty_ratio", "Tỷ lệ container rỗng", "%", Percent, 1, Direction.LowerBetter,
            "TEU container rỗng ÷ tổng TEU dỡ và xếp × 100. Nguồn TOS.", Threshold: 25, Tolerance: 0.08),

        // RoRo (contract v1.7 mục 12.2)
        new("roro_units", "Số xe RoRo", "xe", Number, 0, Direction.HigherBetter,
            "Số xe RoRo đã dỡ hoặc xếp ở cầu tàu (mỗi dòng tác nghiệp RoRo đã xong là 1 xe). Nguồn TOS."),
        new("roro_tonnes", "Khối lượng RoRo", "tấn", Number, 1, Direction.HigherBetter,
            "Tổng khối lượng hàng RoRo đã dỡ hoặc xếp; dòng ghi trên 100 coi là kg và đổi sang tấn. Nguồn TOS."),
        new("roro_calls", "Lượt tàu RoRo", "lượt", Number, 0, Direction.HigherBetter,
            "Số chuyến tàu có tác nghiệp RoRo. Nguồn TOS."),
        new("roro_units_per_call", "Xe bình quân/lượt tàu", "xe/lượt", Number, 0, Direction.HigherBetter,
            "Số xe RoRo ÷ số lượt tàu RoRo."),

        // Hiệu suất khai thác
        new("bph", "Năng suất giải phóng tàu", "moves/giờ", Number, 1, Direction.HigherBetter,
            "Tổng lần nâng hạ container ở cầu (kể cả đảo chuyển) ÷ tổng giờ tàu nằm cầu (ATD − giờ cập cầu), các chuyến có kỳ ghi nhận trong kỳ. "
            + "Bỏ chuyến nằm cầu quá 7 ngày (dữ liệu lỗi, sà lan gộp tháng). Nguồn TOS."),
        new("port_stay", "Thời gian tàu ở cảng", "giờ", Number, 1, Direction.LowerBetter,
            "Bình quân (ATD − ATA) mỗi lượt tàu, gồm chờ cầu và làm hàng tại cầu, theo kỳ ghi nhận. Bỏ chuyến nằm cầu quá 7 ngày. Nguồn TOS."),
        // 70%: ngưỡng UNCTAD cho cảng nhiều cầu, quá mức này tàu bắt đầu phải chờ cầu.
        new("berth_occupancy", "Chiếm dụng cầu bến", "%", Percent, 1, Direction.LowerBetter,
            "Tổng giờ tàu nằm cầu ở BERTH1, BERTH2 trong kỳ ÷ (2 cầu × 24 giờ × số ngày) × 100. Chỉ tính tàu có làm container hoặc RoRo. "
            + "Trên 70% tàu bắt đầu phải chờ cầu. Nguồn TOS.",
            Threshold: 70, WarnBound: 80),
        new("dwell_time", "Thời gian lưu bãi", "ngày", Number, 1, Direction.LowerBetter,
            "Số ngày bình quân từ lúc container vào bãi tới lúc rời cảng, các container rời cảng trong kỳ. Bỏ container lưu quá 365 ngày. Nguồn TOS."),
        new("truck_turnaround", "Thời gian xe qua cảng", "phút", Number, 0, Direction.LowerBetter,
            "Thời gian bình quân từ lúc xe vào cổng tới lúc ra cổng, mỗi lượt xe với 1 container, theo ngày vào cổng. Bỏ lượt quá 24 giờ. Nguồn TOS."),

        // Nhân sự
        new("headcount", "Lao động khối khai thác", "người", Number, 0, Direction.Neutral,
            "Số cán bộ có chấm công trong tháng, bình quân các tháng của kỳ. Chỉ khối khai thác: TOS không có chấm công khối văn phòng. Nguồn TOS."),
        new("teu_per_worker", "Năng suất lao động", "TEU/người", Number, 1, Direction.HigherBetter,
            "Sản lượng TEU ÷ lao động khối khai thác bình quân."),

        // Tài chính
        new("revenue", "Doanh thu", "VND", Currency, 1, Direction.HigherBetter,
            "Tổng tiền trước VAT của hoá đơn VAT trong kỳ, bỏ hoá đơn huỷ, ngoại tệ quy đổi theo tỷ giá trên hoá đơn. Nguồn TOS, chưa đối chiếu kế toán."),
        new("revenue_per_teu", "Doanh thu/TEU", "VND/TEU", Currency, 0, Direction.HigherBetter,
            "Doanh thu ÷ sản lượng TEU."),
    ];

    private static readonly Dictionary<string, KpiDefinition> ByCode = All.ToDictionary(k => k.Code);

    public static KpiDefinition Get(string code) => ByCode[code];

    /// <summary>
    /// Chênh lệch nhỏ hơn ngưỡng này (tính bằng % mục tiêu) thì coi như đạt.
    /// Frontend dùng cùng ngưỡng cho mũi tên chênh lệch, xem MET_THRESHOLD_PCT trong kpi-tile.ts.
    /// </summary>
    public const double MetThresholdPct = 0.05;

    /// <summary>"none" khi KPI không có ngưỡng hoặc chưa có số.</summary>
    public static string Status(KpiDefinition def, double? value)
    {
        var target = def.Threshold;
        if (value is null || target is null || def.Direction == Direction.Neutral) return "none";
        // So sánh trên số đã làm tròn như khi hiển thị: tránh "26,0 vs ngưỡng 26" mà vẫn báo cảnh báo.
        var v = Math.Round(value.Value, def.Decimals);
        var t = Math.Round(target.Value, def.Decimals);
        if (t != 0 && Math.Abs(v - t) / Math.Abs(t) * 100 < MetThresholdPct) return "good";
        return def.Direction == Direction.HigherBetter
            ? v >= t ? "good" : v >= (def.WarnBound ?? t * (1 - def.Tolerance)) ? "warning" : "critical"
            : v <= t ? "good" : v <= (def.WarnBound ?? t * (1 + def.Tolerance)) ? "warning" : "critical";
    }
}
