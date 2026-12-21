using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Operations.Public;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Data;

/// <summary>
/// Schema số liệu cảng, tách khỏi schema tài khoản: khác quyền đọc, sao lưu và vòng đời.
/// Gồm danh mục phòng ban (khoá ẩn <see cref="IdColumn"/> giữ thứ tự hiển thị) và số TOS đã đồng bộ (contract mục 12).
/// </summary>
public sealed class PortDbContext(DbContextOptions<PortDbContext> options) : DbContext(options)
{
    public const string IdColumn = "Id";

    /// <summary>Schema riêng trong DB chung (cùng DB với schema auth của tài khoản).</summary>
    public const string Schema = "port";

    public DbSet<Department> Departments => Set<Department>();

    // Số đồng bộ từ TOS (contract mục 12). Khoá IDENTITY bình thường.
    public DbSet<ContainerDaily> ContainerDaily => Set<ContainerDaily>();
    public DbSet<RoroDaily> RoroDaily => Set<RoroDaily>();
    public DbSet<VesselVisit> VesselVisits => Set<VesselVisit>();
    public DbSet<GateDaily> GateDaily => Set<GateDaily>();
    public DbSet<DwellDaily> DwellDaily => Set<DwellDaily>();
    public DbSet<RevenueDaily> RevenueDaily => Set<RevenueDaily>();
    public DbSet<StaffMonthly> StaffMonthly => Set<StaffMonthly>();
    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();
    public DbSet<SyncSchedule> SyncSchedules => Set<SyncSchedule>();

    /// <summary>Kế hoạch và định mức nhập tay (contract v1.19 mục 20.5).</summary>
    public DbSet<OpsTarget> OpsTargets => Set<OpsTarget>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        // SQL Server không lập chỉ mục được cột nvarchar(max): mọi chuỗi nằm trong chỉ mục cần độ dài cố định.
        b.Entity<Department>(e =>
        {
            // Khoá do seed gán theo thứ tự danh mục (DepartmentCatalog), không để SQL Server sinh IDENTITY.
            e.Property<long>(IdColumn).ValueGeneratedNever();
            e.HasKey(IdColumn);
            e.Property(d => d.Code).HasMaxLength(16);
            e.HasIndex(d => d.Code).IsUnique();
        });
        ConfigureTos(b);
        TosRawModel.Configure(b);
    }

    private static void ConfigureTos(ModelBuilder b)
    {
        // Độ dài theo cột gốc của TOS (ShipKey nvarchar(20), OprID nvarchar(20)...). Khoá duy nhất = đúng chiều gom nhóm của câu
        // đọc TOS: đồng bộ chèn trùng là lỗi lập trình, phải vỡ ngay thay vì âm thầm nhân đôi số.
        b.Entity<ContainerDaily>(e =>
        {
            e.Property(x => x.ShipKey).HasMaxLength(20);
            e.Property(x => x.Operator).HasMaxLength(20);
            e.Property(x => x.JobType).HasMaxLength(2);
            e.Property(x => x.CargoClass).HasMaxLength(1);
            e.Property(x => x.FullEmpty).HasMaxLength(1);
            e.Property(x => x.Size).HasMaxLength(1);
            e.HasIndex(x => new { x.WorkDate, x.ShipKey, x.Operator, x.JobType, x.CargoClass, x.FullEmpty, x.Size }).IsUnique();
            e.HasIndex(x => x.ShipKey);
        });
        b.Entity<RoroDaily>(e =>
        {
            e.Property(x => x.ShipKey).HasMaxLength(20);
            e.Property(x => x.Operator).HasMaxLength(20);
            e.Property(x => x.JobType).HasMaxLength(2);
            e.Property(x => x.CargoClass).HasMaxLength(1);
            e.Property(x => x.Tonnes).HasPrecision(18, 3);
            e.HasIndex(x => new { x.WorkDate, x.ShipKey, x.Operator, x.JobType, x.CargoClass }).IsUnique();
            e.HasIndex(x => x.ShipKey);
        });
        b.Entity<VesselVisit>(e =>
        {
            e.HasKey(x => x.ShipKey);
            e.Property(x => x.ShipKey).HasMaxLength(20);
            e.Property(x => x.ShipId).HasMaxLength(20);
            e.Property(x => x.ShipYear).HasMaxLength(4);
            e.Property(x => x.ShipVoy).HasMaxLength(4);
            e.Property(x => x.Operator).HasMaxLength(20);
            e.Property(x => x.Berth).HasMaxLength(10);
            e.Property(x => x.ManualReason).HasMaxLength(500);
            e.Property(x => x.ManualBy).HasMaxLength(64);
            e.Ignore(x => x.Period);
            e.HasIndex(x => x.DefaultPeriod);
            e.HasIndex(x => x.ManualPeriod);
        });
        // Mỗi ngày (tháng) đúng 1 dòng: đồng bộ chèn trùng là lỗi lập trình, phải vỡ ngay thay vì âm thầm nhân đôi số.
        b.Entity<GateDaily>(e =>
        {
            e.Property(x => x.Minutes).HasPrecision(19, 4);
            e.HasIndex(x => x.Day).IsUnique();
        });
        b.Entity<DwellDaily>(e =>
        {
            e.Property(x => x.Days).HasPrecision(19, 4);
            e.HasIndex(x => x.Day).IsUnique();
        });
        b.Entity<RevenueDaily>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(19, 2);
            e.HasIndex(x => x.Day).IsUnique();
        });
        b.Entity<StaffMonthly>(e => e.HasIndex(x => x.Month).IsUnique());
        b.Entity<SyncRun>(e =>
        {
            e.Property(x => x.Status).HasMaxLength(16);
            e.Property(x => x.RequestedBy).HasMaxLength(64);
            e.Property(x => x.Error).HasMaxLength(SyncRun.ErrorMaxLength);
            e.HasIndex(x => x.Status);
        });
        b.Entity<SyncSchedule>(e =>
        {
            e.ToTable("SyncSchedule");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.UpdatedBy).HasMaxLength(64);
            e.HasData(new SyncSchedule { Id = SyncSchedule.SingletonId, Enabled = false, IntervalHours = SyncSchedule.DefaultIntervalHours });
        });
        b.Entity<OpsTarget>(e =>
        {
            // Duy nhất theo (Key, Year, Month): khoá chính luôn, không cần cột Id.
            e.HasKey(x => new { x.Key, x.Year, x.Month });
            e.Property(x => x.Key).HasMaxLength(32);
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.UpdatedBy).HasMaxLength(64);
        });
    }
}
