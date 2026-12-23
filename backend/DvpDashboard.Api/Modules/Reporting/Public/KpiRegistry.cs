
namespace DvpDashboard.Api.Modules.Reporting.Public;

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
            "Tổng số container dỡ và xếp ở cầu tàu trong kỳ, quy đổi ra TEU (cont 20 feet là 1 TEU, cont 40 và 45 feet là 2 TEU). Không tính cont đảo chuyển."),
        new("vessel_calls", "Lượt tàu", "lượt", Number, 0, Direction.HigherBetter,
            "Số chuyến tàu container đã vào làm hàng trong kỳ."),
        new("boxes", "Số container", "cont", Number, 0, Direction.Neutral,
            "Số container đã dỡ và xếp trong kỳ."),
        new("teu_per_call", "TEU bình quân/lượt tàu", "TEU/lượt", Number, 0, Direction.HigherBetter,
            "Trung bình mỗi chuyến tàu làm được bao nhiêu TEU."),
        // Contract v1.10: không có ngưỡng (25% trước đây là số tự đặt). Có ngưỡng phòng Khai thác duyệt thì thêm Threshold.
        new("empty_ratio", "Tỷ lệ container rỗng", "%", Percent, 1, Direction.LowerBetter,
            "Trong tổng sản lượng, container rỗng chiếm bao nhiêu phần trăm."),

        // RoRo (contract v1.7 mục 12.2)
        new("roro_units", "Số xe RoRo", "xe", Number, 0, Direction.HigherBetter,
            "Số ô tô, xe máy chuyên dùng đã dỡ hoặc xếp ở cầu tàu trong kỳ."),
        new("roro_tonnes", "Khối lượng RoRo", "tấn", Number, 1, Direction.HigherBetter,
            "Tổng trọng lượng xe và hàng RoRo đã dỡ hoặc xếp trong kỳ."),
        new("roro_calls", "Lượt tàu RoRo", "lượt", Number, 0, Direction.HigherBetter,
            "Số chuyến tàu có làm hàng RoRo trong kỳ."),
        new("roro_units_per_call", "Xe bình quân/lượt tàu", "xe/lượt", Number, 0, Direction.HigherBetter,
            "Trung bình mỗi chuyến tàu RoRo làm được bao nhiêu xe."),

        // Hiệu suất khai thác
        new("bph", "Năng suất giải phóng tàu", "moves/giờ", Number, 1, Direction.HigherBetter,
            "Trung bình mỗi giờ tàu nằm ở cầu thì nâng hạ được bao nhiêu lượt container, kể cả đảo chuyển. Không tính chuyến nằm cầu quá 7 ngày."),
        new("port_stay", "Thời gian tàu ở cảng", "giờ", Number, 1, Direction.LowerBetter,
            "Trung bình một chuyến tàu ở cảng bao lâu, kể cả lúc chờ cầu và lúc làm hàng. Không tính chuyến nằm cầu quá 7 ngày."),
        // Contract v1.10: không có ngưỡng (70% trước đây chưa được Cảng duyệt).
        new("berth_occupancy", "Chiếm dụng cầu bến", "%", Percent, 1, Direction.LowerBetter,
            "Trong kỳ, hai cầu tàu bận bao nhiêu phần trăm thời gian. Chỉ tính tàu làm hàng container hoặc RoRo."),
        new("dwell_time", "Thời gian lưu bãi", "ngày", Number, 1, Direction.LowerBetter,
            "Trung bình một container nằm ở bãi bao nhiêu ngày trước khi rời cảng. Không tính cont nằm quá một năm."),
        new("truck_turnaround", "Thời gian xe qua cảng", "phút", Number, 0, Direction.LowerBetter,
            "Trung bình một xe mất bao lâu từ lúc vào cổng đến lúc ra cổng. Không tính lượt quá 24 giờ."),

        // Nhân sự
        new("headcount", "Lao động khối khai thác", "người", Number, 0, Direction.Neutral,
            "Số người có chấm công trong tháng, lấy trung bình các tháng của kỳ. Mới chỉ có khối khai thác, chưa có khối văn phòng."),
        new("teu_per_worker", "Năng suất lao động", "TEU/người", Number, 1, Direction.HigherBetter,
            "Trung bình mỗi người khối khai thác làm được bao nhiêu TEU."),

        // Tài chính
        new("revenue", "Doanh thu", "VND", Currency, 1, Direction.HigherBetter,
            "Tổng tiền chưa VAT trên các hoá đơn trong kỳ, không tính hoá đơn đã huỷ, ngoại tệ đổi theo tỷ giá ghi trên hoá đơn. Số này chưa đối chiếu với kế toán."),
        new("revenue_per_teu", "Doanh thu/TEU", "VND/TEU", Currency, 0, Direction.HigherBetter,
            "Trung bình mỗi TEU mang về bao nhiêu doanh thu."),

        // Điều hành Container, Điều hành Ô tô (contract v1.19 mục 20). Kế hoạch, định mức nhập tay (mục 20.5); chưa nhập thì số là null.
        new("teu_plan", "Kế hoạch sản lượng", "TEU", Number, 0, Direction.Neutral,
            "Kế hoạch TEU của kỳ. Nếu chỉ xem một phần của tháng thì kế hoạch được chia đều theo ngày; thiếu kế hoạch tháng nào thì để trống."),
        new("teu_plan_pct", "Hoàn thành kế hoạch", "%", Percent, 1, Direction.HigherBetter,
            "Đã làm được bao nhiêu phần trăm kế hoạch TEU của kỳ."),
        new("roro_plan", "Kế hoạch số xe", "xe", Number, 0, Direction.Neutral,
            "Kế hoạch số xe của kỳ. Nếu chỉ xem một phần của tháng thì kế hoạch được chia đều theo ngày; thiếu kế hoạch tháng nào thì để trống."),
        new("roro_plan_pct", "Hoàn thành kế hoạch", "%", Percent, 1, Direction.HigherBetter,
            "Đã làm được bao nhiêu phần trăm kế hoạch số xe của kỳ."),
        new("roro_uph", "Năng suất xe/giờ", "xe/giờ", Number, 1, Direction.HigherBetter,
            "Trung bình mỗi giờ làm được bao nhiêu xe, tính từ xe đầu tiên đến xe cuối cùng của mỗi chuyến. Không tính chuyến chỉ có một xe."),
        new("roro_yard_avg", "Tồn bãi ô tô bình quân", "xe", Number, 0, Direction.Neutral,
            "Trung bình cuối mỗi ngày trong bãi còn bao nhiêu xe."),
        new("now_disch_bph", "Năng suất nhập", "moves/giờ", Number, 1, Direction.HigherBetter,
            "Các tàu đang ở cầu dỡ được bao nhiêu cont một giờ, tính từ cont đầu tiên đến cont cuối cùng."),
        new("now_load_bph", "Năng suất xuất", "moves/giờ", Number, 1, Direction.HigherBetter,
            "Các tàu đang ở cầu xếp được bao nhiêu cont một giờ, tính từ cont đầu tiên đến cont cuối cùng."),
        new("now_bph", "Năng suất bình quân", "moves/giờ", Number, 1, Direction.HigherBetter,
            "Các tàu đang ở cầu dỡ và xếp được bao nhiêu cont một giờ, tính từ lượt đầu tiên đến lượt cuối cùng."),
        new("now_truck_minutes", "Thời gian xe qua cảng", "phút", Number, 0, Direction.LowerBetter,
            "Trung bình một xe mất bao lâu từ lúc vào cổng đến lúc ra cổng, tính các xe đã ra trong ngày. Không tính lượt quá 24 giờ."),
        new("now_uph", "Năng suất xe/giờ", "xe/giờ", Number, 1, Direction.HigherBetter,
            "Các tàu RoRo đang ở cầu làm được bao nhiêu xe một giờ, tính từ xe đầu tiên đến xe cuối cùng."),
        new("now_yard_units", "Xe trong bãi", "xe", Number, 0, Direction.Neutral,
            "Số xe đang đỗ trong bãi, đã vào mà chưa ra."),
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
