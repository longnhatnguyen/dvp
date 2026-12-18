using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DvpDashboard.Api.Data.Tos;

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
}

public sealed class TosCntrDetailsRow
{
    public decimal Id { get; set; }
    public DateTime? DateIn { get; set; }
    public DateTime? DateOut { get; set; }
    public DateTime? UpdateTime { get; set; }
}

public sealed class TosRoroCargoRow
{
    public Guid RowGuid { get; set; }
    public string ShipKey { get; set; } = "";
    public string? OprId { get; set; }
    public string CargoClass { get; set; } = "";
    public decimal Weight { get; set; }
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
            // Khoảng ngày (xoá, tính lại) và tác nghiệp cuối của chuyến (MAX(Fdate) theo ShipKey).
            e.HasIndex(x => x.Fdate);
            e.HasIndex(x => new { x.ShipKey, x.Fdate }).IncludeProperties(x => x.JobStatus);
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
            e.HasIndex(x => x.TimeIn);
        });
        b.Entity<TosCntrDetailsRow>(e =>
        {
            Table(e, TosRawTables.CntrDetails);
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("ID").HasColumnType("numeric(18, 0)").ValueGeneratedNever();
            Date(e.Property(x => x.DateIn), "DateIn");
            Date(e.Property(x => x.DateOut), "DateOut");
            Date(e.Property(x => x.UpdateTime), TosRawTables.UpdateTime);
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
            e.HasIndex(x => x.ShipKey);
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
