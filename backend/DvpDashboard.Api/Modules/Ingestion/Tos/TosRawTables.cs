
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
            "DMethod_CD", "StartDate"]);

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
            "CntrNo", "ISO_SZTP", "CARGO_TYPE", "OprID", "Status", "cBlock"]);

    /// <summary>Chi tiết hàng RoRo (chuyến, hãng, loại, khối lượng). Danh mục: 34.619 dòng cả bảng ở 18/12/2026.</summary>
    public static readonly TosRawTable RoroCargo = new("RORO_CARGO_DETAILS", "rowguid", null,
        ["rowguid", "ShipKey", "OprID", "CargoClass", "Weight", UpdateTime,
            // v1.19 mục 20.1: hãng xe, tồn bãi ô tô.
            "Manufacturer", "DateIn", "DateOut"]);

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

    /// <summary>Bảng có ngày nghiệp vụ: chép lại trọn khoảng (bước a) và lấy dòng sửa muộn theo <see cref="UpdateTime"/> (bước b).</summary>
    public static readonly IReadOnlyList<TosRawTable> Dated = [QuayJob, RoroQuayJob, GateMonitor, CntrDetails];

    /// <summary>Bảng danh mục nhỏ: chép cả bảng, so với bản chép để biết dòng đổi.</summary>
    public static readonly IReadOnlyList<TosRawTable> Catalogs = [VesselSchedule, RoroCargo, Block];

    public static readonly IReadOnlyList<TosRawTable> All = [.. Dated, .. Catalogs];

    /// <summary>
    /// (v1.19) Bảng tác nghiệp được thêm cột ở mục 20.1: dòng cũ trong bản chép trống cột mới, phải chép lại lịch sử một lần. Migration
    /// <c>OpsDhktV119</c> ghi dấu <see cref="TosRawCopy.RecopyMarkPrefix"/> + tên bảng vào <c>tos.SyncWatermark</c> cho đúng các bảng này
    /// (chép cứng tên trong migration). RORO_CARGO_DETAILS là danh mục, tự chép lại khi so khác cột mới; RORO_QUAYJOB, VESSEL_SCHEDULE
    /// không đổi cột nên không chép lại.
    /// </summary>
    public static readonly IReadOnlyList<TosRawTable> RecopiedV119 = [QuayJob, GateMonitor, CntrDetails];

    /// <summary>Collation cột chuỗi của TOS (RTC_TEST). Giữ ở bản chép để GROUP BY, JOIN gộp chuỗi khác hoa thường, khoảng trắng cuối như TOS.</summary>
    public const string Collation = "SQL_Latin1_General_CP1_CI_AS";
}
