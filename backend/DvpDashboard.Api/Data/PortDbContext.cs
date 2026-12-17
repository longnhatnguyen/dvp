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
    }

    private static void WithShadowId<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : class
    {
        e.Property<long>(IdColumn).ValueGeneratedNever();
        e.HasKey(IdColumn);
    }
}
