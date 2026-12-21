using System.Data.Common;
using DvpDashboard.Api.Modules.Ingestion.Public;

namespace DvpDashboard.Api.Modules.Ingestion.Tos;

/// <summary>
/// Đọc TOS (chỉ đọc), contract v1.14 mục 12.1: chỉ cột thô của các bảng trong <see cref="TosRawTables"/>, lọc theo ngày nghiệp vụ hoặc
/// <c>update_time</c>. Không gom nhóm, không luật nghiệp vụ: mọi tính toán chạy trên bản chép ở DB dashboard (<see cref="LocalFacts"/>).
/// Bản thật: <see cref="SqlTosSource"/>. Test dùng bản giả qua interface này, không bao giờ gọi TOS thật.
/// </summary>
public interface ITosSource
{
    /// <summary>Giờ hiện tại của TOS (giờ Việt Nam), cùng đồng hồ với <c>update_time</c>. Làm mốc cho bước lấy dòng sửa muộn lần sau.</summary>
    Task<DateTime> NowAsync(CancellationToken ct);

    /// <summary>Mở reader các cột <see cref="TosRawTable.Columns"/> (đúng tên, đúng thứ tự). Người gọi đọc hết rồi dispose.</summary>
    Task<TosRows> ReadAsync(TosRawQuery query, CancellationToken ct);
}

/// <summary>
/// Bộ lọc 1 lần đọc. <see cref="From"/>/<see cref="ToExclusive"/>: ngày nghiệp vụ (<see cref="TosRawTable.BusinessDate"/>) trong
/// [From, ToExclusive). <see cref="ChangedAfter"/>: <c>update_time</c> sau mốc này. Không có cả hai: cả bảng (chỉ cho bảng danh mục).
/// <see cref="Take"/> (v1.17, đọc theo trang): tối đa bấy nhiêu dòng, theo thứ tự <see cref="TosRawTable.Key"/> tăng dần, chỉ các dòng có
/// khoá lớn hơn <see cref="AfterKey"/> (khoá dòng cuối của trang trước; null ở trang đầu).
/// <see cref="Open"/> (v1.19): chỉ dòng có ngày nghiệp vụ NULL (cont chưa ra bãi), không kèm lọc ngày.
/// </summary>
public sealed record TosRawQuery(TosRawTable Table, DateTime? From = null, DateTime? ToExclusive = null, DateTime? ChangedAfter = null,
    int? Take = null, object? AfterKey = null, bool Open = false)
{
    /// <summary>(v1.19 mục 20.1) Ảnh chụp mọi dòng đang mở (ngày nghiệp vụ NULL).</summary>
    public static TosRawQuery OpenRows(TosRawTable table) => new(table, Open: true);

    public static TosRawQuery Window(TosRawTable table, DateOnly from, DateOnly to) =>
        new(table, from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));

    public static TosRawQuery Changes(TosRawTable table, DateTime after) => new(table, ChangedAfter: after);

    public static TosRawQuery Whole(TosRawTable table) => new(table);
}

/// <summary>Reader của 1 lần đọc TOS, kèm các đối tượng phải đóng theo (lệnh, kết nối).</summary>
public sealed class TosRows(DbDataReader reader, params IAsyncDisposable[] owners) : IAsyncDisposable
{
    public DbDataReader Reader => reader;

    public async ValueTask DisposeAsync()
    {
        await reader.DisposeAsync();
        foreach (var owner in owners) await owner.DisposeAsync();
    }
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

public sealed record TosGateDay(DateOnly Day, int Trucks, decimal Minutes);

public sealed record TosDwellDay(DateOnly Day, int Containers, decimal Days);
