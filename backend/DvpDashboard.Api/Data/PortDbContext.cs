using DvpDashboard.Api.Data.Tos;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Data;

/// <summary>Một dòng doanh thu hoặc chi phí của 1 tháng. <see cref="FinanceMonth"/> dựng lại từ các dòng này.</summary>
public sealed class FinanceLine
{
    public const string Revenue = "revenue";
    public const string Cost = "cost";

    /// <summary>Tăng theo thứ tự ghi. Dựng lại dictionary theo đúng thứ tự này để tổng số thực cộng cùng thứ tự với bản mock.</summary>
    public long Id { get; set; }
    public DateOnly Month { get; set; }
    /// <summary><see cref="Revenue"/> hoặc <see cref="Cost"/>.</summary>
    public string Kind { get; set; } = "";
    public string Item { get; set; } = "";
    public double Amount { get; set; }
}

/// <summary>
/// DB số liệu cảng, tách khỏi DB tài khoản: khác quyền đọc, sao lưu và vòng đời.
/// Bảng sự kiện dùng khoá ẩn <see cref="IdColumn"/> tăng theo thứ tự ghi; truy vấn luôn sắp theo cột này
/// để phép cộng số thực chạy cùng thứ tự với bản mock (đổi thứ tự cộng làm lệch vài bit cuối).
/// </summary>
public sealed class PortDbContext(DbContextOptions<PortDbContext> options) : DbContext(options)
{
    public const string IdColumn = "Id";

    /// <summary>Schema riêng trong DB chung (cùng DB với schema auth của tài khoản).</summary>
    public const string Schema = "port";

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Berth> Berths => Set<Berth>();
    public DbSet<VesselCall> VesselCalls => Set<VesselCall>();
    public DbSet<CraneShift> CraneShifts => Set<CraneShift>();
    public DbSet<YardDay> YardDays => Set<YardDay>();
    public DbSet<GateDay> GateDays => Set<GateDay>();
    public DbSet<EquipmentMonth> Equipment => Set<EquipmentMonth>();
    public DbSet<WorkforceMonth> Workforce => Set<WorkforceMonth>();
    public DbSet<FinanceLine> FinanceLines => Set<FinanceLine>();
    public DbSet<PlanMonth> Plans => Set<PlanMonth>();

    // Số đồng bộ từ TOS (contract mục 12). Khoá IDENTITY bình thường: không cần thứ tự ghi như bảng mock.
    public DbSet<ContainerDaily> ContainerDaily => Set<ContainerDaily>();
    public DbSet<RoroDaily> RoroDaily => Set<RoroDaily>();
    public DbSet<VesselVisit> VesselVisits => Set<VesselVisit>();
    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        // SQL Server không lập chỉ mục được cột nvarchar(max): mọi chuỗi nằm trong chỉ mục cần độ dài cố định.
        b.Entity<Department>().Property(d => d.Code).HasMaxLength(16);
        b.Entity<Berth>().Property(x => x.Name).HasMaxLength(64);
        b.Entity<YardDay>().Property(y => y.Block).HasMaxLength(32);
        b.Entity<EquipmentMonth>().Property(x => x.Type).HasMaxLength(64);
        b.Entity<WorkforceMonth>().Property(w => w.DepartmentCode).HasMaxLength(16);
        b.Entity<FinanceLine>().Property(f => f.Item).HasMaxLength(128);
        // Khoá do seed gán theo thứ tự ghi, không để SQL Server sinh IDENTITY (chèn giá trị khoá tường minh sẽ lỗi).
        b.Entity<FinanceLine>().Property(f => f.Id).ValueGeneratedNever();
        b.Entity<Department>(e =>
        {
            WithShadowId(e);
            e.HasIndex(d => d.Code).IsUnique();
        });
        b.Entity<Berth>(e =>
        {
            WithShadowId(e);
            e.HasIndex(x => x.Name).IsUnique();
        });
        b.Entity<VesselCall>(e =>
        {
            WithShadowId(e);
            e.HasIndex(c => c.Date);
        });
        b.Entity<CraneShift>(e =>
        {
            WithShadowId(e);
            e.HasIndex(s => s.Date);
        });
        b.Entity<YardDay>(e =>
        {
            WithShadowId(e);
            e.HasIndex(y => new { y.Date, y.Block }).IsUnique();
        });
        b.Entity<GateDay>(e =>
        {
            WithShadowId(e);
            e.HasIndex(g => g.Date).IsUnique();
        });
        b.Entity<EquipmentMonth>(e =>
        {
            WithShadowId(e);
            e.HasIndex(x => new { x.Month, x.Type }).IsUnique();
        });
        b.Entity<WorkforceMonth>(e =>
        {
            WithShadowId(e);
            e.HasIndex(w => new { w.Month, w.DepartmentCode }).IsUnique();
            e.HasIndex(w => new { w.DepartmentCode, w.Month });
        });
        b.Entity<FinanceLine>(e =>
        {
            e.HasIndex(f => new { f.Month, f.Kind, f.Item }).IsUnique();
            e.Property(f => f.Kind).HasMaxLength(16);
        });
        b.Entity<PlanMonth>(e =>
        {
            WithShadowId(e);
            e.HasIndex(p => p.Month).IsUnique();
        });
        ConfigureTos(b);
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
        b.Entity<SyncRun>(e =>
        {
            e.Property(x => x.Status).HasMaxLength(16);
            e.Property(x => x.RequestedBy).HasMaxLength(64);
            e.Property(x => x.Error).HasMaxLength(SyncRun.ErrorMaxLength);
            e.HasIndex(x => x.Status);
        });
    }

    private static void WithShadowId<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : class
    {
        e.Property<long>(IdColumn).ValueGeneratedNever();
        e.HasKey(IdColumn);
    }
}
