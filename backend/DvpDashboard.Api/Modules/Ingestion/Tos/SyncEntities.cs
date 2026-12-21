using DvpDashboard.Api.Modules.Ingestion.Public;

namespace DvpDashboard.Api.Modules.Ingestion.Tos;

/// <summary>
/// Sản lượng container đã gom từ TOS: 1 dòng = 1 ngày tác nghiệp × chuyến × hãng × tác nghiệp × CntrClass × hàng/rỗng × cỡ.
/// Đủ để drill-down tới chuyến và hãng, không chép từng container. Đồng bộ thay toàn bộ dòng trong khoảng ngày đã đọc.
/// </summary>
public sealed class ContainerDaily
{
    public long Id { get; set; }
    public DateOnly WorkDate { get; set; }
    /// <summary>Tháng của <see cref="WorkDate"/>; dùng làm kỳ ghi nhận khi chuyến không có trong <see cref="VesselVisit"/>.</summary>
    public DateOnly WorkMonth { get; set; }
    public string ShipKey { get; set; } = "";
    public string Operator { get; set; } = "";
    /// <summary>DS dỡ, LD xếp, SD/SL/SS đảo chuyển (<see cref="TosRules.IsThroughput"/>).</summary>
    public string JobType { get; set; } = "";
    /// <summary><c>CntrClass</c> của TOS: 1 nhập, 2 lưu bãi, 3 xuất.</summary>
    public string CargoClass { get; set; } = "";
    /// <summary>F hàng, E rỗng.</summary>
    public string FullEmpty { get; set; } = "";
    /// <summary>Ký tự đầu ISO_SZTP: 2, 4, L.</summary>
    public string Size { get; set; } = "";
    public int Boxes { get; set; }
    public int Teu { get; set; }
}

/// <summary>Sản lượng RoRo đã gom: 1 dòng = 1 ngày tác nghiệp × chuyến × hãng × tác nghiệp × CargoClass.</summary>
public sealed class RoroDaily
{
    public long Id { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateOnly WorkMonth { get; set; }
    public string ShipKey { get; set; } = "";
    public string Operator { get; set; } = "";
    public string JobType { get; set; } = "";
    public string CargoClass { get; set; } = "";
    public int Units { get; set; }
    /// <summary>Đã đổi kg sang tấn theo <see cref="TosRules.RoroTonnes(decimal, decimal)"/>.</summary>
    public decimal Tonnes { get; set; }
}

/// <summary>
/// Một chuyến tàu và kỳ ghi nhận của nó. Đồng bộ chỉ ghi các trường lấy từ TOS và <see cref="DefaultPeriod"/>;
/// các trường <c>Manual*</c> chỉ đổi qua API sửa tay, đồng bộ không bao giờ ghi đè.
/// </summary>
public sealed class VesselVisit
{
    public string ShipKey { get; set; } = "";
    public string? ShipId { get; set; }
    public string? ShipYear { get; set; }
    public string? ShipVoy { get; set; }
    public string? Operator { get; set; }
    public string? Berth { get; set; }
    /// <summary>Giờ TOS (Việt Nam).</summary>
    public DateTime? Ata { get; set; }
    public DateTime? BerthDate { get; set; }
    public DateTime? Atd { get; set; }
    public DateTime? LastWork { get; set; }
    /// <summary>Ngày đầu tháng, tính lại mỗi lần đồng bộ (<see cref="TosRules.DefaultPeriod"/>).</summary>
    public DateOnly DefaultPeriod { get; set; }
    /// <summary>Ngày đầu tháng do người dùng chọn; null là theo mặc định.</summary>
    public DateOnly? ManualPeriod { get; set; }
    public string? ManualReason { get; set; }
    public string? ManualBy { get; set; }
    /// <summary>Giờ UTC.</summary>
    public DateTime? ManualAtUtc { get; set; }

    public DateOnly Period => ManualPeriod ?? DefaultPeriod;
}

/// <summary>Lượt xe qua cổng của 1 ngày (theo TimeIn), chỉ các lượt có thời gian hợp lệ (<see cref="TosRules.MaxTruckMinutes"/>).</summary>
public sealed class GateDaily
{
    public long Id { get; set; }
    public DateOnly Day { get; set; }
    public int Trucks { get; set; }
    /// <summary>Tổng phút trong cảng của các lượt trên.</summary>
    public decimal Minutes { get; set; }
}

/// <summary>Cont rời bãi trong 1 ngày (theo DateOut), chỉ các cont có thời gian lưu hợp lệ (<see cref="TosRules.MaxDwellDays"/>).</summary>
public sealed class DwellDaily
{
    public long Id { get; set; }
    public DateOnly Day { get; set; }
    public int Containers { get; set; }
    /// <summary>Tổng số ngày lưu bãi của các cont trên.</summary>
    public decimal Days { get; set; }
}

/// <summary>Doanh thu hoá đơn VAT hợp lệ của 1 ngày (theo INV_DATE), đã quy đổi VND, chưa VAT.</summary>
public sealed class RevenueDaily
{
    public long Id { get; set; }
    public DateOnly Day { get; set; }
    public int Invoices { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>Số cán bộ khối khai thác có chấm công trong 1 tháng. Gom theo tháng vì số người khác nhau không cộng được từ số theo ngày.</summary>
public sealed class StaffMonthly
{
    public long Id { get; set; }
    /// <summary>Ngày đầu tháng.</summary>
    public DateOnly Month { get; set; }
    public int Headcount { get; set; }
}

/// <summary>Một lần đồng bộ (contract mục 12.1).</summary>
public sealed class SyncRun
{
    public const string Running = "running";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const int ErrorMaxLength = 1000;

    public long Id { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    /// <summary><see cref="Running"/>, <see cref="Succeeded"/> hoặc <see cref="Failed"/>.</summary>
    public string Status { get; set; } = Running;
    public string RequestedBy { get; set; } = "";
    public int ContainerRows { get; set; }
    public int RoroRows { get; set; }
    public int VesselRows { get; set; }
    public int GateRows { get; set; }
    public int DwellRows { get; set; }
    public int RevenueRows { get; set; }
    public int StaffRows { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Lịch đồng bộ tự động (contract v1.11 mục 12.5). Bảng đúng 1 dòng <see cref="SingletonId"/>, có sẵn từ migration (mặc định tắt, 2 giờ):
/// PUT chỉ cập nhật, không chèn, nên 2 lần lưu cùng lúc không vỡ khoá chính.
/// </summary>
public sealed class SyncSchedule
{
    public const int SingletonId = 1;
    public const int DefaultIntervalHours = 2;

    public int Id { get; set; }
    public bool Enabled { get; set; }
    public int IntervalHours { get; set; } = DefaultIntervalHours;
    /// <summary>(v1.13) Số ngày lấy lại khi đồng bộ không gửi <c>from</c>. Null: từ đầu tháng trước (mặc định).</summary>
    public int? LookbackDays { get; set; }
    /// <summary>Null khi chưa ai lưu lịch lần nào.</summary>
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}
