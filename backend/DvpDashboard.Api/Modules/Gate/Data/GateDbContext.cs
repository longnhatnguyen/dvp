using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Gate.Data;

/// <summary>Một lượt người qua cửa (contract mục 22.1). Không xoá qua API; v1.24 sửa được qua PUT (giữ At, RecordedBy).</summary>
public sealed class Pass
{
    public long Id { get; set; }
    public string IdNumber { get; set; } = "";

    /// <summary>v1.27: <c>CCCD</c> hoặc <c>CMND</c>. Dòng trước v1.27 nhận <c>CCCD</c> (mặc định cột).</summary>
    public string DocType { get; set; } = GateRules.Cccd;

    public string FullName { get; set; } = "";
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string Direction { get; set; } = "";
    public string? Note { get; set; }

    /// <summary>Giờ server lúc lưu, offset 0 (UTC). Client không gửi giờ.</summary>
    public DateTimeOffset At { get; set; }

    public string RecordedBy { get; set; } = "";

    /// <summary>v1.24: lý do lần sửa gần nhất (sửa nhiều lần thì ghi đè; lịch sử đầy đủ ở nhật ký <c>gate.edit</c>). Null nếu chưa sửa.</summary>
    public string? EditReason { get; set; }

    public string? EditedBy { get; set; }

    /// <summary>Giờ server lúc sửa gần nhất (UTC). Khác <see cref="At"/>: At là giờ ghi gốc, không bao giờ đổi.</summary>
    public DateTimeOffset? EditedAt { get; set; }
}

/// <summary>v1.25: một lần sửa lượt. Ghi cùng giao dịch với lần sửa; không sửa, không xoá qua API.</summary>
public sealed class PassEdit
{
    public long Id { get; set; }
    public long PassId { get; set; }
    public string Reason { get; set; } = "";
    public string EditedBy { get; set; } = "";
    public DateTimeOffset EditedAt { get; set; }

    /// <summary>JSON mảng chuỗi <c>tên: 'cũ' → 'mới'</c>. Rỗng (<c>[]</c>) với dòng chép từ trước v1.25.</summary>
    public string Changes { get; set; } = "[]";
}

/// <summary>Schema <c>gate</c>, migration riêng (<c>Migrations/Gate</c>), cùng DB với <c>auth</c>, <c>port</c>. Chỉ module Gate dùng.</summary>
public sealed class GateDbContext(DbContextOptions<GateDbContext> options) : DbContext(options)
{
    public const string Schema = "gate";

    public DbSet<Pass> Passes => Set<Pass>();
    public DbSet<PassEdit> PassEdits => Set<PassEdit>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        b.Entity<Pass>(e =>
        {
            e.ToTable("Passes");
            e.HasKey(p => p.Id);
            e.Property(p => p.IdNumber).HasMaxLength(GateRules.IdNumberLength).IsUnicode(false).IsFixedLength(false);
            e.Property(p => p.DocType).HasMaxLength(4).IsUnicode(false).HasDefaultValue(GateRules.Cccd);
            e.Property(p => p.FullName).HasMaxLength(GateRules.FullNameMaxLength);
            e.Property(p => p.Gender).HasMaxLength(10);
            e.Property(p => p.Direction).HasMaxLength(3).IsUnicode(false);
            e.Property(p => p.Note).HasMaxLength(GateRules.NoteMaxLength);
            e.Property(p => p.RecordedBy).HasMaxLength(64);
            e.Property(p => p.EditReason).HasMaxLength(GateRules.EditReasonMaxLength);
            e.Property(p => p.EditedBy).HasMaxLength(256);
            e.HasIndex(p => new { p.IdNumber, p.At });
            e.HasIndex(p => p.At);
        });
        b.Entity<PassEdit>(e =>
        {
            e.ToTable("PassEdits");
            e.HasKey(x => x.Id);
            e.Property(x => x.Reason).HasMaxLength(GateRules.EditReasonMaxLength);
            e.Property(x => x.EditedBy).HasMaxLength(256);
            e.Property(x => x.Changes).HasMaxLength(4000);
            e.HasOne<Pass>().WithMany().HasForeignKey(x => x.PassId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.PassId, x.EditedAt });
        });
    }
}
