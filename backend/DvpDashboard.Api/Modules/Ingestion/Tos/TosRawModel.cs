using DvpDashboard.Api.Modules.Ingestion.Public;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DvpDashboard.Api.Modules.Ingestion.Tos;

// Bản chép thô các bảng TOS (contract v1.14 mục 12.1). Lớp entity chỉ để EF sinh migration; đồng bộ đọc, ghi bằng SQL sinh từ
// TosRawTables. Kiểu cột giống hệt TOS (đo bằng INFORMATION_SCHEMA trên RTC_TEST 18/12/2026).

public sealed class TosQuayJobRow
{
    public decimal Id { get; set; }
    public DateTime? Fdate { get; set; }
    public string ShipKey { get; set; } = "";
    public string? OprId { get; set; }
    public string? JobTypeRf { get; set; }
    public string CntrClass { get; set; } = "";
    public string? Status { get; set; }
    public string? IsoSztp { get; set; }
    public string? JobStatus { get; set; }
    public DateTime? UpdateTime { get; set; }
    public string? DMethodCd { get; set; }
    public DateTime? StartDate { get; set; }
    public string? CntrNo { get; set; }
    public string? CargoType { get; set; }
    public string? CMaLoaiPt1 { get; set; }
    public string? DMethodOutCd { get; set; }
}

public sealed class TosRoroQuayJobRow
{
    public Guid RowGuid { get; set; }
    public DateTime? Fdate { get; set; }
    public string? MasterRowGuid { get; set; }
    public string? JobTypeRf { get; set; }
    public string? JobStatus { get; set; }
    public DateTime? UpdateTime { get; set; }
}

public sealed class TosGateMonitorRow
{
    public Guid RowGuid { get; set; }
    public DateTime? TimeIn { get; set; }
    public DateTime? TimeOut { get; set; }
    public DateTime? UpdateTime { get; set; }
    public string? TruckNo { get; set; }
    public string? CntrNo { get; set; }
    public string? CjModeCd { get; set; }
    public string? CBlock { get; set; }
    public string? CBay { get; set; }
    public string? CRow { get; set; }
    public string? CTier { get; set; }
    public string? EquNo { get; set; }
}

public sealed class TosCntrDetailsRow
{
    public decimal Id { get; set; }
    public DateTime? DateIn { get; set; }
    public DateTime? DateOut { get; set; }
    public DateTime? UpdateTime { get; set; }
    public string? CntrNo { get; set; }
    public string? IsoSztp { get; set; }
    public string? CargoType { get; set; }
    public string? OprId { get; set; }
    public string? Status { get; set; }
    public string? CBlock { get; set; }
    public string? CmStatus { get; set; }
    public string? LocalSzpt { get; set; }
    public string? CjModeCd { get; set; }
}

public sealed class TosRoroCargoRow
{
    public Guid RowGuid { get; set; }
    public string ShipKey { get; set; } = "";
    public string? OprId { get; set; }
    public string CargoClass { get; set; } = "";
    public decimal Weight { get; set; }
    public DateTime? UpdateTime { get; set; }
    public string? Manufacturer { get; set; }
    public DateTime? DateIn { get; set; }
    public DateTime? DateOut { get; set; }
    public string? CmStatus { get; set; }
    public string? CBlock { get; set; }
}

/// <summary>(v1.28) Danh mục tàu. Kiểu cột như TOS (đo INFORMATION_SCHEMA trên RTC_TEST 21/12/2026), cũng vậy cho 4 lớp sau.</summary>
public sealed class TosVesselRow
{
    public Guid RowGuid { get; set; }
    public string ShipId { get; set; } = "";
    public string? ShipName { get; set; }
    public string? VesselType { get; set; }
    public bool IsRoroVessel { get; set; }
    public DateTime? UpdateTime { get; set; }
}

public sealed class TosRoroBlockRow
{
    public Guid RowGuid { get; set; }
    public string Block { get; set; } = "";
    public int? MxBay { get; set; }
    public int? MxRow { get; set; }
    public DateTime? UpdateTime { get; set; }
}

public sealed class TosRoroMnfLdRow
{
    public Guid RowGuid { get; set; }
    public string ShipKey { get; set; } = "";
    public string CargoClass { get; set; } = "";
    public string? Manufacturer { get; set; }
    public string VinNo { get; set; } = "";
    public DateTime? UpdateTime { get; set; }
}

public sealed class TosCargoTypeRow
{
    public Guid RowGuid { get; set; }
    public string? Code { get; set; }
    public string? Description { get; set; }
    public DateTime? UpdateTime { get; set; }
}

public sealed class TosEquipmentRow
{
    public Guid RowGuid { get; set; }
    public string EquNo { get; set; } = "";
    public string? EquType1 { get; set; }
    public string? MkrName { get; set; }
    public DateTime? UpdateTime { get; set; }
}

/// <summary>(v1.19) Khối bãi container. Kiểu cột như TOS (đo INFORMATION_SCHEMA trên RTC_TEST 21/12/2026).</summary>
public sealed class TosBlockRow
{
    public Guid RowGuid { get; set; }
    public string Block { get; set; } = "";
    public decimal? Capacity { get; set; }
    public decimal? RfPlugNo { get; set; }
    public bool IsVirtual { get; set; }
    public DateTime? UpdateTime { get; set; }
}

public sealed class TosVesselScheduleRow
{
    public string ShipKey { get; set; } = "";
    public string? ShipId { get; set; }
    public string? ShipYear { get; set; }
    public string? ShipVoy { get; set; }
    public string? OprCd { get; set; }
    public string? BerthNo { get; set; }
    public DateTime? Ata { get; set; }
    public DateTime? BerthDate { get; set; }
    public DateTime? Atd { get; set; }
    public DateTime? UpdateTime { get; set; }
    /// <summary>(v1.19) Số cont kế hoạch dỡ, xếp và giờ dự kiến làm xong (TOS test trống mọi chuyến).</summary>
    public decimal? DisQty { get; set; }
    public decimal? LoadQty { get; set; }
    public DateTime? Etc { get; set; }
}

/// <summary>
/// Mốc <c>update_time</c> của từng bảng tác nghiệp: giờ TOS lúc bắt đầu đọc của lần đồng bộ thành công gần nhất. Lần sau lấy dòng có
/// <c>update_time</c> sau mốc trừ 15 phút. Bảng trống nghĩa là chưa chép lần nào (lần đầu chép từ <see cref="TosRules.FirstSyncFrom"/>).
/// Thêm 1 dòng <see cref="TosRawCopy.CopiedThroughMark"/>: ngày cuối bản chép đã đủ (00:00), không phải giờ TOS.
/// </summary>
public sealed class TosSyncWatermark
{
    public string TableName { get; set; } = "";
    /// <summary>Giờ TOS (Việt Nam).</summary>
    public DateTime UpdateTime { get; set; }
}

/// <summary>Cấu hình EF của schema <see cref="TosRawTables.Schema"/>. Tên bảng, tên cột lấy từ <see cref="TosRawTables"/>.</summary>
public static class TosRawModel
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<TosQuayJobRow>(e =>
        {
            Table(e, TosRawTables.QuayJob);
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("ID").HasColumnType("numeric(18, 0)").ValueGeneratedNever();
            Date(e.Property(x => x.Fdate), "Fdate");
            Text(e.Property(x => x.ShipKey), "ShipKey", 20);
            Text(e.Property(x => x.OprId), "OprID", 20);
            Text(e.Property(x => x.JobTypeRf), "Job_Type_RF", 2);
            Text(e.Property(x => x.CntrClass), "CntrClass", 1);
            Text(e.Property(x => x.Status), "Status", 1);
            Text(e.Property(x => x.IsoSztp), "ISO_SZTP", 4);
            Text(e.Property(x => x.JobStatus), "Job_Status", 1);
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
            // v1.19: cột mới nullable (dòng chép trước v1.19 trống tới lần chép lại).
            Text(e.Property(x => x.DMethodCd), "DMethod_CD", 10);
            Date(e.Property(x => x.StartDate), "StartDate");
            // v1.28: cột mới nullable (CntrNo NOT NULL ở TOS; dòng chép trước v1.28 trống tới lần chép lại).
            Text(e.Property(x => x.CntrNo), "CntrNo", 11);
            Text(e.Property(x => x.CargoType), "CARGO_TYPE", 2);
            Text(e.Property(x => x.CMaLoaiPt1), "cMaLoaiPT1", 10);
            Text(e.Property(x => x.DMethodOutCd), "DMethod_OUT_CD", 10);
            // Khoảng ngày (xoá, tính lại) và tác nghiệp cuối của chuyến (MAX(Fdate) theo ShipKey).
            // v1.19: kèm cột của câu Điều hành (tác nghiệp theo ngày, tàu ở cầu) để khỏi tra lại bảng từng dòng (đo 21/12: 0,5 s và 0,3 s).
            e.HasIndex(x => x.Fdate).IncludeProperties(x => new { x.ShipKey, x.JobTypeRf, x.JobStatus, x.DMethodCd });
            e.HasIndex(x => new { x.ShipKey, x.Fdate }).IncludeProperties(x => new { x.JobStatus, x.JobTypeRf });
        });
        b.Entity<TosRoroQuayJobRow>(e =>
        {
            Table(e, TosRawTables.RoroQuayJob);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Date(e.Property(x => x.Fdate), "Fdate");
            e.Property(x => x.MasterRowGuid).HasColumnName("MASTER_ROWGUID").HasColumnType("char(36)").UseCollation(TosRawTables.Collation);
            Text(e.Property(x => x.JobTypeRf), "Job_Type_RF", 2);
            Text(e.Property(x => x.JobStatus), "Job_Status", 1);
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
            e.HasIndex(x => x.Fdate);
        });
        b.Entity<TosGateMonitorRow>(e =>
        {
            Table(e, TosRawTables.GateMonitor);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Date(e.Property(x => x.TimeIn), "TimeIn");
            Date(e.Property(x => x.TimeOut), "TimeOut");
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
            // v1.19. CntrNo NOT NULL ở TOS nhưng nullable ở bản chép: dòng chép trước v1.19 chưa có.
            Text(e.Property(x => x.TruckNo), "TruckNo", 20);
            Text(e.Property(x => x.CntrNo), "CntrNo", 11);
            Text(e.Property(x => x.CjModeCd), "CJMode_CD", 4);
            Text(e.Property(x => x.CBlock), "cBlock", 3);
            Text(e.Property(x => x.CBay), "cBay", 3);
            Text(e.Property(x => x.CRow), "cRow", 3);
            Text(e.Property(x => x.CTier), "cTier", 3);
            Text(e.Property(x => x.EquNo), "EQU_NO", 10);
            e.HasIndex(x => x.TimeIn);
            // Xe trong cảng (chế độ Hiện tại) và thời gian qua cổng theo ngày ra.
            e.HasIndex(x => x.TimeOut);
        });
        b.Entity<TosCntrDetailsRow>(e =>
        {
            Table(e, TosRawTables.CntrDetails);
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("ID").HasColumnType("numeric(18, 0)").ValueGeneratedNever();
            Date(e.Property(x => x.DateIn), "DateIn");
            Date(e.Property(x => x.DateOut), "DateOut");
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
            Text(e.Property(x => x.CntrNo), "CntrNo", 15);
            Text(e.Property(x => x.IsoSztp), "ISO_SZTP", 4);
            Text(e.Property(x => x.CargoType), "CARGO_TYPE", 2);
            Text(e.Property(x => x.OprId), "OprID", 20);
            Text(e.Property(x => x.Status), "Status", 1);
            Text(e.Property(x => x.CBlock), "cBlock", 3);
            Text(e.Property(x => x.CmStatus), "CMStatus", 1);
            Text(e.Property(x => x.LocalSzpt), "LocalSZPT", 10);
            Text(e.Property(x => x.CjModeCd), "CJMode_CD", 4);
            e.HasIndex(x => x.DateOut);
        });
        b.Entity<TosRoroCargoRow>(e =>
        {
            Table(e, TosRawTables.RoroCargo);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Text(e.Property(x => x.ShipKey), "ShipKey", 20);
            Text(e.Property(x => x.OprId), "OprID", 20);
            Text(e.Property(x => x.CargoClass), "CargoClass", 1);
            e.Property(x => x.Weight).HasColumnName("Weight").HasPrecision(18, 8);
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
            Text(e.Property(x => x.Manufacturer), "Manufacturer", 2019);
            Date(e.Property(x => x.DateIn), "DateIn");
            Date(e.Property(x => x.DateOut), "DateOut");
            Text(e.Property(x => x.CmStatus), "CMStatus", 1);
            Text(e.Property(x => x.CBlock), "cBlock", 3);
            e.HasIndex(x => x.ShipKey);
        });
        b.Entity<TosBlockRow>(e =>
        {
            Table(e, TosRawTables.Block);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Text(e.Property(x => x.Block), "BLOCK", 3);
            e.Property(x => x.Capacity).HasColumnName("CAPACITY").HasColumnType("numeric(10, 0)");
            e.Property(x => x.RfPlugNo).HasColumnName("RFPLUG_NO").HasColumnType("numeric(5, 0)");
            e.Property(x => x.IsVirtual).HasColumnName("IS_VIRTUAL");
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
        });
        b.Entity<TosVesselRow>(e =>
        {
            Table(e, TosRawTables.Vessels);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Text(e.Property(x => x.ShipId), "ShipID", 20);
            Text(e.Property(x => x.ShipName), "ShipName", 30);
            Text(e.Property(x => x.VesselType), "VESSEL_TYPE", 2);
            e.Property(x => x.IsRoroVessel).HasColumnName("IsROROVessel");
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
        });
        b.Entity<TosRoroBlockRow>(e =>
        {
            Table(e, TosRawTables.RoroBlock);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Text(e.Property(x => x.Block), "BLOCK", 3);
            e.Property(x => x.MxBay).HasColumnName("MXBAY");
            e.Property(x => x.MxRow).HasColumnName("MXROW");
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
        });
        b.Entity<TosRoroMnfLdRow>(e =>
        {
            Table(e, TosRawTables.RoroMnfLd);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Text(e.Property(x => x.ShipKey), "ShipKey", 20);
            Text(e.Property(x => x.CargoClass), "CargoClass", 1);
            Text(e.Property(x => x.Manufacturer), "Manufacturer", 2019);
            Text(e.Property(x => x.VinNo), "VINNo", 2019);
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
        });
        b.Entity<TosCargoTypeRow>(e =>
        {
            Table(e, TosRawTables.CargoType);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Text(e.Property(x => x.Code), "Code", 2);
            Text(e.Property(x => x.Description), "Description", 64);
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
        });
        b.Entity<TosEquipmentRow>(e =>
        {
            Table(e, TosRawTables.Equipments);
            e.HasKey(x => x.RowGuid);
            e.Property(x => x.RowGuid).HasColumnName("rowguid").ValueGeneratedNever();
            Text(e.Property(x => x.EquNo), "EQU_NO", 10);
            Text(e.Property(x => x.EquType1), "EQU_TYPE1", 5);
            Text(e.Property(x => x.MkrName), "MKR_NAME", 20);
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
        });
        b.Entity<TosVesselScheduleRow>(e =>
        {
            Table(e, TosRawTables.VesselSchedule);
            // Khoá chuỗi theo collation không phân biệt hoa thường của TOS: 2 ShipKey chỉ khác hoa thường không thể cùng có, như trên TOS.
            e.HasKey(x => x.ShipKey);
            Text(e.Property(x => x.ShipKey), "ShipKey", 20);
            Text(e.Property(x => x.ShipId), "ShipID", 20);
            Text(e.Property(x => x.ShipYear), "ShipYear", 4);
            Text(e.Property(x => x.ShipVoy), "ShipVoy", 4);
            Text(e.Property(x => x.OprCd), "Opr_CD", 10);
            Text(e.Property(x => x.BerthNo), "BERTH_NO", 10);
            Date(e.Property(x => x.Ata), "ATA");
            Date(e.Property(x => x.BerthDate), "BerthDate");
            Date(e.Property(x => x.Atd), "ATD");
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
            e.Property(x => x.DisQty).HasColumnName("DIS_QTY").HasColumnType("numeric(10, 0)");
            e.Property(x => x.LoadQty).HasColumnName("LOAD_QTY").HasColumnType("numeric(10, 0)");
            Date(e.Property(x => x.Etc), "ETC");
        });
        b.Entity<TosSyncWatermark>(e =>
        {
            e.ToTable("SyncWatermark", TosRawTables.Schema);
            e.HasKey(x => x.TableName);
            e.Property(x => x.TableName).HasMaxLength(64);
            e.Property(x => x.UpdateTime).HasColumnType("datetime");
        });
    }

    private static void Table<T>(EntityTypeBuilder<T> e, TosRawTable table) where T : class =>
        e.ToTable(table.Name, TosRawTables.Schema);

    private static void Text(PropertyBuilder p, string column, int length) =>
        p.HasColumnName(column).HasMaxLength(length).UseCollation(TosRawTables.Collation);

    private static void Date(PropertyBuilder p, string column) =>
        p.HasColumnName(column).HasColumnType("datetime");
}
