namespace DvpDashboard.Api.Data.Tos;

/// <summary>
/// Đọc TOS (chỉ đọc). Mỗi hàm trả số đã gom nhóm trên TOS cho khoảng ngày tác nghiệp [<c>from</c>, <c>to</c>], hai đầu đều lấy.
/// Bản thật: <see cref="SqlTosSource"/>. Test dùng bản giả qua interface này, không bao giờ gọi TOS thật.
/// </summary>
public interface ITosSource
{
    Task<IReadOnlyList<TosContainerGroup>> GetContainerMovesAsync(DateOnly from, DateOnly to, CancellationToken ct);

    Task<IReadOnlyList<TosRoroGroup>> GetRoroMovesAsync(DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>Các chuyến có tác nghiệp container hoặc RoRo trong khoảng, kèm mốc thời gian để tính kỳ ghi nhận.</summary>
    Task<IReadOnlyList<TosVessel>> GetVesselsAsync(DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>Lượt xe qua cổng có thời gian hợp lệ, theo ngày vào cổng.</summary>
    Task<IReadOnlyList<TosGateDay>> GetGateDaysAsync(DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>Cont rời bãi có thời gian lưu hợp lệ, theo ngày ra.</summary>
    Task<IReadOnlyList<TosDwellDay>> GetDwellDaysAsync(DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>Doanh thu hoá đơn VAT hợp lệ, theo ngày hoá đơn.</summary>
    Task<IReadOnlyList<TosRevenueDay>> GetRevenueDaysAsync(DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>Số cán bộ có chấm công theo tháng. Người gọi truyền trọn tháng: số người khác nhau của nửa tháng không phải số của tháng.</summary>
    Task<IReadOnlyList<TosStaffMonth>> GetStaffMonthsAsync(DateOnly from, DateOnly to, CancellationToken ct);
}

public sealed record TosGateDay(DateOnly Day, int Trucks, decimal Minutes);

public sealed record TosDwellDay(DateOnly Day, int Containers, decimal Days);

public sealed record TosRevenueDay(DateOnly Day, int Invoices, decimal Amount);

/// <summary><paramref name="Month"/>: ngày đầu tháng.</summary>
public sealed record TosStaffMonth(DateOnly Month, int Headcount);

/// <summary>Số container đã xong ở cầu tàu, gom theo ngày × chuyến × hãng × tác nghiệp × CntrClass × hàng/rỗng × cỡ. Chuỗi trống thay cho NULL.</summary>
public sealed record TosContainerGroup(
    DateOnly WorkDate, string ShipKey, string Operator, string JobType, string CargoClass, string FullEmpty, string Size, int Boxes);

/// <summary>
/// Số xe RoRo gom theo ngày × chuyến × hãng × tác nghiệp × CargoClass. Khối lượng tách 2 phần theo
/// <see cref="TosRules.RoroKgThreshold"/>: phần đã là tấn và phần ghi theo kg (đổi bằng <see cref="TosRules.RoroTonnes(decimal, decimal)"/>).
/// </summary>
public sealed record TosRoroGroup(
    DateOnly WorkDate, string ShipKey, string Operator, string JobType, string CargoClass, int Units, decimal TonnesPart, decimal KgPart);

/// <summary>Một chuyến tàu. Giờ theo giờ TOS (Việt Nam). Chuyến không có trong VESSEL_SCHEDULE thì mọi trường lịch là null.</summary>
public sealed record TosVessel(
    string ShipKey,
    string? ShipId,
    string? ShipYear,
    string? ShipVoy,
    string? Operator,
    string? Berth,
    DateTime? Ata,
    DateTime? BerthDate,
    DateTime? Atd,
    DateTime? LastWork);
