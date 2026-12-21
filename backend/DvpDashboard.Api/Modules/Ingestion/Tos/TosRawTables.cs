
namespace DvpDashboard.Api.Modules.Ingestion.Tos;

/// <summary>
/// Một bảng TOS được chép thô về schema <see cref="TosRawTables.Schema"/> (contract v1.14 mục 12.1 "Cách chép"): cùng tên bảng, cùng tên cột,
/// chỉ các cột cần cho số liệu. <see cref="BusinessDate"/> null là bảng danh mục, chép cả bảng mỗi lần.
/// </summary>
public sealed record TosRawTable(string Name, string Key, string? BusinessDate, IReadOnlyList<string> Columns)
{
    /// <summary>Danh sách cột trong ngoặc vuông, đúng thứ tự <see cref="Columns"/>. Tên lấy từ hằng trong code, không từ đầu vào ngoài.</summary>
    public string ColumnList => string.Join(", ", Columns.Select(c => $"[{c}]"));
}

/// <summary>
/// Danh mục bảng và cột chép từ TOS. Một chỗ duy nhất: câu SELECT trên TOS (<see cref="SqlTosSource"/>), bảng tạm và câu ghi ở local
/// (<see cref="TosRawCopy"/>) đều sinh từ đây. Cấu hình EF của schema <c>tos</c> (<see cref="TosRawModel"/>) phải khớp danh sách này;
/// lệch thì SqlBulkCopy báo lỗi ngay ở lần đồng bộ đầu (có test so 2 bên).
/// </summary>
public static class TosRawTables
{
    public const string Schema = "tos";
    public const string UpdateTime = "update_time";

    /// <summary>Tác nghiệp container ở cầu tàu. Nguồn của <see cref="ContainerDaily"/> và tác nghiệp cuối của chuyến.</summary>
    public static readonly TosRawTable QuayJob = new("QUAYJOB", "ID", "Fdate",
        ["ID", "Fdate", "ShipKey", "OprID", "Job_Type_RF", "CntrClass", "Status", "ISO_SZTP", "Job_Status", UpdateTime,
            // v1.19 mục 20.1: CY/Shipside và giờ bắt đầu tác nghiệp.
            "DMethod_CD", "StartDate",
            // v1.28 mục 20.1b: số cont, loại hàng, phương án (Local Size), phương thức ra.
            "CntrNo", "CARGO_TYPE", "cMaLoaiPT1", "DMethod_OUT_CD"]);

    /// <summary>Tác nghiệp RoRo. Nối <see cref="RoroCargo"/> qua <c>MASTER_ROWGUID</c> (chuỗi 36 ký tự) = <c>rowguid</c>.</summary>
    public static readonly TosRawTable RoroQuayJob = new("RORO_QUAYJOB", "rowguid", "Fdate",
        ["rowguid", "Fdate", "MASTER_ROWGUID", "Job_Type_RF", "Job_Status", UpdateTime]);

    /// <summary>Lượt xe qua cổng, theo ngày vào cổng.</summary>
    public static readonly TosRawTable GateMonitor = new("GATE_MONITOR", "rowguid", "TimeIn",
        ["rowguid", "TimeIn", "TimeOut", UpdateTime,
            // v1.19 mục 20.1: xe trong cảng. TruckNo là dữ liệu cá nhân: chỉ ra khỏi API với quyền opc.scope.plate.
            "TruckNo", "CntrNo", "CJMode_CD", "cBlock", "cBay", "cRow", "cTier", "EQU_NO"]);

    /// <summary>Container trong bãi, theo ngày ra bãi.</summary>
    public static readonly TosRawTable CntrDetails = new("CNTR_DETAILS", "ID", "DateOut",
        ["ID", "DateIn", "DateOut", UpdateTime,
            // v1.19 mục 20.1: tồn bãi theo loại hàng, hãng, lấp đầy bãi.
            "CntrNo", "ISO_SZTP", "CARGO_TYPE", "OprID", "Status", "cBlock",
            // v1.28 mục 20.1b: trạng thái cont (I, O, S, D, B, R, Z), Local Size, chế độ khai thác.
            "CMStatus", "LocalSZPT", "CJMode_CD"]);

    /// <summary>Chi tiết hàng RoRo (chuyến, hãng, loại, khối lượng). Danh mục: 34.619 dòng cả bảng ở 18/12/2026.</summary>
    public static readonly TosRawTable RoroCargo = new("RORO_CARGO_DETAILS", "rowguid", null,
        ["rowguid", "ShipKey", "OprID", "CargoClass", "Weight", UpdateTime,
            // v1.19 mục 20.1: hãng xe, tồn bãi ô tô.
            "Manufacturer", "DateIn", "DateOut",
            // v1.28 mục 20.1b: trạng thái xe, khối bãi ô tô.
            "CMStatus", "cBlock"]);

    /// <summary>Lịch tàu. Danh mục: 8.766 dòng cả bảng ở 18/12/2026.</summary>
    public static readonly TosRawTable VesselSchedule = new("VESSEL_SCHEDULE", "ShipKey", null,
        ["ShipKey", "ShipID", "ShipYear", "ShipVoy", "Opr_CD", "BERTH_NO", "ATA", "BerthDate", "ATD", UpdateTime,
            // v1.19 (bổ sung 21/12): kế hoạch dỡ/xếp và giờ dự kiến xong của tàu. Danh mục: so cả dòng nên tự chép lại khi TOS có số.
            "DIS_QTY", "LOAD_QTY", "ETC"]);

    /// <summary>
    /// (v1.19) Khối bãi container: sức chứa (ô 20') cho tỷ lệ lấp đầy. Danh mục: 90 dòng ở 21/12/2026. Không có ShipKey: không làm chuyến
    /// nào phải tính lại khi đổi.
    /// </summary>
    public static readonly TosRawTable Block = new("BLOCK", "rowguid", null,
        ["rowguid", "BLOCK", "CAPACITY", "RFPLUG_NO", "IS_VIRTUAL", UpdateTime]);

    /// <summary>(v1.28) Danh mục tàu (607 dòng ở 21/12/2026). Khoá <c>rowguid</c>: TOS không có khoá chính, rowguid NOT NULL và không trùng.</summary>
    public static readonly TosRawTable Vessels = new("VESSELS", "rowguid", null,
        ["rowguid", "ShipID", "ShipName", "VESSEL_TYPE", "IsROROVessel", UpdateTime]);

    /// <summary>(v1.28) Khối bãi ô tô (6 dòng ở 21/12/2026). Khoá chính của TOS là <c>rowguid</c>.</summary>
    public static readonly TosRawTable RoroBlock = new("RORO_BLOCK", "rowguid", null,
        ["rowguid", "BLOCK", "MXBAY", "MXROW", UpdateTime]);

    /// <summary>
    /// (v1.28) Manifest xe RoRo (1.753 dòng ở 21/12/2026). Khoá chính của TOS là <c>rowguid</c>. Có <c>ShipKey</c> nhưng chưa dùng trong
    /// số liệu: đổi không làm chuyến nào phải tính lại (xem <see cref="ShipLinked"/>).
    /// </summary>
    public static readonly TosRawTable RoroMnfLd = new("RORO_MNF_LD", "rowguid", null,
        ["rowguid", "ShipKey", "CargoClass", "Manufacturer", "VINNo", UpdateTime]);

    /// <summary>(v1.28) Danh mục loại hàng (24 dòng). Khoá <c>rowguid</c> như <see cref="Vessels"/>.</summary>
    public static readonly TosRawTable CargoType = new("CARGO_TYPE", "rowguid", null,
        ["rowguid", "Code", "Description", UpdateTime]);

    /// <summary>(v1.28) Thiết bị (103 dòng): số hiệu, loại (<c>EQU_TYPE1</c>), tên (<c>MKR_NAME</c>). Khoá <c>rowguid</c> như <see cref="Vessels"/>.</summary>
    public static readonly TosRawTable Equipments = new("EQUIPMENTS", "rowguid", null,
        ["rowguid", "EQU_NO", "EQU_TYPE1", "MKR_NAME", UpdateTime]);

    /// <summary>Bảng có ngày nghiệp vụ: chép lại trọn khoảng (bước a) và lấy dòng sửa muộn theo <see cref="UpdateTime"/> (bước b).</summary>
    public static readonly IReadOnlyList<TosRawTable> Dated = [QuayJob, RoroQuayJob, GateMonitor, CntrDetails];

    /// <summary>Bảng danh mục nhỏ: chép cả bảng, so với bản chép để biết dòng đổi.</summary>
    public static readonly IReadOnlyList<TosRawTable> Catalogs = [VesselSchedule, RoroCargo, Block, Vessels, RoroBlock, RoroMnfLd, CargoType, Equipments];

    /// <summary>
    /// Danh mục mà dòng đổi làm chuyến của nó (<c>ShipKey</c>) phải tính lại kỳ ghi nhận. Khác <see cref="RoroMnfLd"/> (v1.28): cũng có
    /// ShipKey nhưng chỉ chép về, chưa vào số; tính theo cột ShipKey thì lần chép đầu 1.753 dòng bắt tính lại mọi chuyến RoRo vô ích.
    /// </summary>
    public static readonly IReadOnlyList<TosRawTable> ShipLinked = [VesselSchedule, RoroCargo];

    public static readonly IReadOnlyList<TosRawTable> All = [.. Dated, .. Catalogs];

    /// <summary>
    /// (v1.19) Bảng tác nghiệp được thêm cột ở mục 20.1: dòng cũ trong bản chép trống cột mới, phải chép lại lịch sử một lần. Migration
    /// <c>OpsDhktV119</c> ghi dấu <see cref="TosRawCopy.RecopyMarkPrefix"/> + tên bảng vào <c>tos.SyncWatermark</c> cho đúng các bảng này
    /// (chép cứng tên trong migration). RORO_CARGO_DETAILS là danh mục, tự chép lại khi so khác cột mới; RORO_QUAYJOB, VESSEL_SCHEDULE
    /// không đổi cột nên không chép lại.
    /// </summary>
    public static readonly IReadOnlyList<TosRawTable> RecopiedV119 = [QuayJob, GateMonitor, CntrDetails];

    /// <summary>
    /// (v1.28) Như <see cref="RecopiedV119"/>, cho mục 20.1b: migration <c>TosRawMoreV128</c> ghi dấu chép lại cho QUAYJOB, CNTR_DETAILS.
    /// RORO_CARGO_DETAILS là danh mục (tự chép lại khi so khác); GATE_MONITOR, RORO_QUAYJOB không đổi cột.
    /// </summary>
    public static readonly IReadOnlyList<TosRawTable> RecopiedV128 = [QuayJob, CntrDetails];

    /// <summary>Collation cột chuỗi của TOS (RTC_TEST). Giữ ở bản chép để GROUP BY, JOIN gộp chuỗi khác hoa thường, khoảng trắng cuối như TOS.</summary>
    public const string Collation = "SQL_Latin1_General_CP1_CI_AS";
}
