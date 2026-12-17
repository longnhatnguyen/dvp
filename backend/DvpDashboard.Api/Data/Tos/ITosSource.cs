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
}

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
