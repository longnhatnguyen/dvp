namespace DvpDashboard.Api.Data.Tos;

/// <summary>
/// Định nghĩa số liệu lấy từ TOS (contract mục 12.2, 12.3). Mọi nơi tính TEU, sản lượng, tấn RoRo hay kỳ ghi nhận đều gọi về đây;
/// câu SQL đọc TOS chỉ gom nhóm và nhận ngưỡng qua tham số lấy từ lớp này, không tự định nghĩa lại.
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
    /// Tấn của 1 nhóm dòng RoRo khi TOS đã cộng sẵn theo 2 phần: phần dưới ngưỡng (đã là tấn) và phần trên ngưỡng (kg).
    /// Phải cho cùng kết quả với cộng <see cref="RoroTonnes"/> từng dòng (có test).
    /// </summary>
    public static decimal RoroTonnes(decimal tonnesPart, decimal kgPart) => tonnesPart + kgPart / 1000m;

    /// <summary>
    /// Nhãn <c>RORO_CARGO_DETAILS.CargoClass</c>. Dữ liệu thật cho thấy mã này trùng chiều hàng (1 luôn đi với dỡ, 3 luôn đi với xếp,
    /// giống <c>CLASS_SHIPMENT</c>: 1 nhập, 3 xuất) và cả hai mã đều chủ yếu là xe con. Chưa có xác nhận của phòng Khai thác:
    /// đổi nhãn chỉ sửa ở đây.
    /// </summary>
    public static string RoroClassLabel(string cargoClass) => cargoClass switch
    {
        "1" => "Nhập (mã 1)",
        "3" => "Xuất (mã 3)",
        "" => "Không rõ loại",
        _ => $"Mã {cargoClass}",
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

    /// <summary>Giờ TOS (Việt Nam) sang UTC.</summary>
    public static DateTime ToUtc(DateTime tosLocal) => DateTime.SpecifyKind(tosLocal - VietnamOffset, DateTimeKind.Utc);

    /// <summary>Hôm nay theo giờ Việt Nam.</summary>
    public static DateOnly TodayInVietnam(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime + VietnamOffset);
}
