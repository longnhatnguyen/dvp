using DvpDashboard.Api.Modules.Ingestion.Tos;

namespace DvpDashboard.Api.Modules.Ingestion.Public;

/// <summary>
/// Định nghĩa số liệu lấy từ TOS (contract mục 12.2, 12.3). Mọi nơi tính TEU, sản lượng, tấn RoRo hay kỳ ghi nhận đều gọi về đây;
/// câu SQL gom số trên bản chép TOS (<see cref="LocalFacts"/>, v1.14) chỉ gom nhóm và nhận ngưỡng qua tham số lấy từ lớp này, không tự định nghĩa lại.
/// </summary>
public static class TosRules
{
    /// <summary>Dỡ khỏi tàu. Cùng với <see cref="Load"/> là sản lượng thông qua.</summary>
    public const string Discharge = "DS";

    /// <summary>Xếp lên tàu.</summary>
    public const string Load = "LD";

    /// <summary>Container rỗng (<c>QUAYJOB.Status</c>). Hàng là <c>F</c>.</summary>
    public const string Empty = "E";

    /// <summary>Giờ trong TOS là giờ Việt Nam, không có múi giờ.</summary>
    public static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    /// <summary>
    /// Tác nghiệp có tính vào sản lượng thông qua không. Chỉ dỡ và xếp; đảo chuyển (<c>SD</c>, <c>SL</c>, <c>SS</c>) là nâng hạ
    /// thật nhưng hàng không qua cảng, nên lưu riêng và không cộng (khác bảng số tháng trong tài liệu DB, vốn đếm mọi tác nghiệp).
    /// </summary>
    public static bool IsThroughput(string jobType) => jobType is Discharge or Load;

    /// <summary>
    /// TEU của 1 container theo ký tự đầu mã ISO cỡ-loại: <c>2</c> (20') = 1; <c>4</c> (40') và <c>L</c> (45') = 2.
    /// Mã khác tính 1 để không thổi phồng sản lượng. Dữ liệu thật 2025–2026 gần như chỉ có 3 mã trên, cộng 1 cont mã <c>5</c>
    /// (tính 1 TEU theo luật này).
    /// </summary>
    public static int TeuPerBox(string sizeCode) => sizeCode is "4" or "L" ? 2 : 1;

    /// <summary>Nhãn cỡ container cho báo cáo.</summary>
    public static string SizeLabel(string sizeCode) => sizeCode switch
    {
        "2" => "20'",
        "4" => "40'",
        "L" => "45'",
        "" => "Không rõ cỡ",
        _ => $"Cỡ {sizeCode}",
    };

    /// <summary>
    /// Khối lượng RoRo lớn hơn ngưỡng này (theo đơn vị đang ghi) coi là người nhập gõ theo kg thay vì tấn.
    /// Xe con nặng 1–3 tấn, xe buýt 9–12 tấn; 100 tấn là quá xa với 1 xe, còn 2.796 hay 8.900 (thấy ở dữ liệu thật) rõ là kg.
    /// </summary>
    public const decimal RoroKgThreshold = 100m;

    /// <summary>Tấn của 1 dòng RoRo. Trống hoặc âm là 0.</summary>
    public static decimal RoroTonnes(decimal? weight) => weight switch
    {
        null or <= 0 => 0,
        > RoroKgThreshold => weight.Value / 1000m,
        _ => weight.Value,
    };

    /// <summary>
    /// Tấn của 1 nhóm dòng RoRo khi câu gom đã cộng sẵn theo 2 phần: phần dưới ngưỡng (đã là tấn) và phần trên ngưỡng (kg).
    /// Phải cho cùng kết quả với cộng <see cref="RoroTonnes"/> từng dòng (có test).
    /// </summary>
    public static decimal RoroTonnes(decimal tonnesPart, decimal kgPart) => tonnesPart + kgPart / 1000m;

    /// <summary>
    /// Chiều RoRo theo tác nghiệp (contract v1.7 mục 12.2): dỡ là Nhập, xếp là Xuất. Theo tác nghiệp chứ không theo CargoClass vì mọi dòng
    /// đều có tác nghiệp, còn dòng không nối được chi tiết hàng thì không có CargoClass; trên dữ liệu thật hai cách cho cùng kết quả.
    /// </summary>
    public static string RoroDirectionLabel(string jobType) => jobType switch
    {
        Discharge => "Nhập",
        Load => "Xuất",
        "" => "Không rõ tác nghiệp",
        _ => $"Khác (mã {jobType})",
    };

    /// <summary>Ngày đầu tháng của một ngày.</summary>
    public static DateOnly MonthOf(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>
    /// Kỳ ghi nhận mặc định của 1 chuyến: tháng tàu rời cầu (ATD); chưa rời, hoặc không có trong VESSEL_SCHEDULE (không có ATD),
    /// thì tháng của lần tác nghiệp cuối mà TOS ghi. Không có cả hai thì tháng của ngày tác nghiệp cuối của chuyến trong số vừa
    /// đồng bộ (<paramref name="fallbackWorkDate"/>). Giờ theo giờ TOS (Việt Nam).
    /// </summary>
    public static DateOnly DefaultPeriod(DateTime? atd, DateTime? lastWork, DateOnly fallbackWorkDate) =>
        MonthOf(atd is { } a ? DateOnly.FromDateTime(a) : lastWork is { } w ? DateOnly.FromDateTime(w) : fallbackWorkDate);

    /// <summary>Kỳ sửa tay được cách kỳ mặc định tối đa chừng này tháng: chặn gõ nhầm năm, đủ rộng cho chuyến giáp tháng.</summary>
    public const int MaxManualShiftMonths = 3;

    /// <summary>
    /// Lần đồng bộ đầu (chưa có lần thành công) lấy từ ngày này. Tháng 12/2024 chứ không phải 01/2025: số tháng 1/2025 gom theo kỳ
    /// ghi nhận của chuyến, chuyến rời cầu tháng 1 có thể làm hàng từ tháng 12 (xem <see cref="CoverageStart"/>).
    /// </summary>
    public static readonly DateOnly FirstSyncFrom = new(2024, 12, 1);

    /// <summary>
    /// Ngày đầu phải được đồng bộ để số của khoảng bắt đầu ở <paramref name="start"/> là đủ: ngày 1 của tháng liền trước
    /// (contract v1.6 mục 8, "Độ phủ"). Khác <see cref="MonthOf"/>: lùi thêm 1 tháng, vì chuyến ghi nhận tháng M làm hàng từ M−1.
    /// </summary>
    public static DateOnly CoverageStart(DateOnly start) => MonthOf(start).AddMonths(-1);

    /// <summary>
    /// Tháng đầu tiên có thể có số đủ khi dữ liệu đồng bộ bắt đầu từ <paramref name="earliestSynced"/>: tháng mà
    /// <see cref="CoverageStart"/> của nó không sớm hơn ngày đó. Bắt đầu ngày 1 thì là tháng sau; giữa tháng thì tháng thứ hai sau.
    /// </summary>
    public static DateOnly FirstReportableMonth(DateOnly earliestSynced) =>
        MonthOf(earliestSynced).AddMonths(earliestSynced.Day == 1 ? 1 : 2);

    // ---- Thời gian tàu (contract v1.6 mục 12.2) ----

    /// <summary>
    /// Giờ nằm cầu (ATD − BerthDate) dài hơn mức này coi là dữ liệu lỗi hoặc chuyến giả, bỏ khỏi số thời gian. Dữ liệu thật có
    /// chuyến <c>SLAN…</c> (sà lan gộp cả tháng) nằm cầu 700 giờ và vài chuyến ATD gõ nhầm năm; tàu container thật nằm cầu dưới 5 ngày.
    /// </summary>
    public const double MaxBerthHours = 168;

    /// <summary>Cầu bến của cảng Đình Vũ, mẫu số của chiếm dụng cầu bến. TANVU, PTSC trong bảng BERTHS là bến khác.</summary>
    public static readonly IReadOnlyList<string> DvpBerths = ["BERTH1", "BERTH2"];

    /// <summary>Giờ nằm cầu của 1 chuyến; null nếu thiếu mốc hoặc ngoài khoảng hợp lệ (0, <see cref="MaxBerthHours"/>].</summary>
    public static double? BerthHours(DateTime? berthDate, DateTime? atd) =>
        berthDate is { } b && atd is { } d && (d - b).TotalHours is var h and > 0 and <= MaxBerthHours ? h : null;

    /// <summary>Giờ chờ cầu (BerthDate − ATA) của chuyến hợp lệ; null nếu thiếu ATA hoặc ATA sau giờ cập cầu.</summary>
    public static double? WaitHours(DateTime? ata, DateTime? berthDate, DateTime? atd) =>
        BerthHours(berthDate, atd) is not null && ata is { } a && berthDate is { } b && a <= b ? (b - a).TotalHours : null;

    // ---- Cổng, lưu bãi (contract v1.6 mục 12.2) ----

    /// <summary>
    /// <c>CMStatus</c> của cont/xe trong bãi, dạng danh sách SQL: S = đang xếp (Stacking), Z = đảo chuyển trong bãi (Remarshalling).
    /// Tồn bãi hiện tại cần cả trạng thái này lẫn <c>DateIn</c> (v1.29).
    /// </summary>
    public const string InYardStatuses = "N'S', N'Z'";

    /// <summary>Lượt xe ở trong cảng lâu hơn mức này (TimeOut − TimeIn) là ghi sai giờ ra, bỏ khỏi bình quân.</summary>
    public const int MaxTruckMinutes = 24 * 60;

    /// <summary>Cont nằm bãi lâu hơn mức này (DateOut − DateIn) là ngày vào/ra gõ nhầm năm, bỏ khỏi bình quân.</summary>
    public const int MaxDwellDays = 365;

    // ---- Doanh thu (contract v1.6 mục 12.2) ----

    /// <summary>
    /// Tiền tệ không cần quy đổi. Hoá đơn VND trong TOS vẫn ghi <c>RATE</c> là tỷ giá USD của ngày đó: nhân <c>AMOUNT × RATE</c>
    /// cho mọi dòng (như truy vấn mẫu trong tài liệu DB) thổi doanh thu tháng 3 và 6/2026 lên hàng trăm tỷ.
    /// </summary>
    public const string LocalCurrency = "VND";

    /// <summary>
    /// <c>INV_VAT.PAYMENT_STATUS</c> của hoá đơn đã huỷ. Khác <c>CancelDate</c>: dữ liệu thật có 1 hoá đơn trạng thái <c>C</c> mà không có
    /// ngày huỷ, nên lọc cả hai. <c>U</c> (chưa thu) vẫn là doanh thu.
    /// </summary>
    public const string CancelledPaymentStatus = "C";

    /// <summary>Giờ TOS (Việt Nam) sang UTC.</summary>
    public static DateTime ToUtc(DateTime tosLocal) => DateTime.SpecifyKind(tosLocal - VietnamOffset, DateTimeKind.Utc);

    /// <summary>Hôm nay theo giờ Việt Nam.</summary>
    public static DateOnly TodayInVietnam(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime + VietnamOffset);
}
