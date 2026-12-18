using DvpDashboard.Api.Features.Me;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Auth;

/// <summary>Tài khoản. Không xoá cứng, chỉ khoá (<see cref="IsDisabled"/>). Tên đăng nhập luôn là chữ thường.</summary>
public sealed class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";

    /// <summary>Mã phòng (contract mục 3), null nếu không thuộc phòng nào.</summary>
    public string? DepartmentCode { get; set; }

    /// <summary>Admin đã khoá. Khác với khoá tạm do nhập sai mật khẩu (<see cref="IdentityUser{TKey}.LockoutEnd"/>).</summary>
    public bool IsDisabled { get; set; }

    public bool MustChangePassword { get; set; }

    /// <summary>
    /// Mật khẩu hiện tại do người không giữ vai trò hệ thống cấp (lần tạo hoặc đặt lại gần nhất): người đó biết mật khẩu, nên
    /// không được cấp quyền admin:* (409 temporary_password, VAN_DIJK I1-bis). Khác <see cref="MustChangePassword"/>: người dùng tự đổi
    /// mật khẩu gỡ cờ kia nhưng KHÔNG gỡ cờ này, vì người tự đổi có thể chính là người cấp. Chỉ người giữ vai trò hệ thống đặt lại
    /// mật khẩu mới gỡ được.
    /// </summary>
    public bool PasswordIssuedByNonSystemAdmin { get; set; }

    /// <summary>Giờ UTC.</summary>
    public DateTime? LastLoginAt { get; set; }
}

/// <summary>Vai trò là một gói quyền; quyền lưu ở role claim <see cref="AppClaims.Permission"/>.</summary>
public sealed class AppRole : IdentityRole
{
    /// <summary>IdentityRole không tự sinh ConcurrencyStamp khi tạo (IdentityUser thì có); FE cần nó cho PUT.</summary>
    public AppRole() => ConcurrencyStamp = Guid.NewGuid().ToString();

    public string Description { get; set; } = "";

    /// <summary>Vai trò hệ thống: không xoá được, không bỏ được admin:users và admin:roles.</summary>
    public bool IsSystem { get; set; }
}

/// <summary>Một dòng nhật ký (contract mục 7). Detail viết tiếng Việt, không bao giờ chứa mật khẩu.</summary>
public sealed class AuditEntry
{
    public long Id { get; set; }

    /// <summary>Giờ UTC.</summary>
    public DateTime AtUtc { get; set; }

    public string UserName { get; set; } = "";
    public string Action { get; set; } = "";
    public string Detail { get; set; } = "";
    public string? Ip { get; set; }
}

public sealed class AuthDbContext(DbContextOptions<AuthDbContext> options) : IdentityDbContext<AppUser, AppRole, string>(options)
{
    /// <summary>Schema riêng trong DB chung: tách quyền và sao lưu với số liệu cảng (schema port).</summary>
    public const string Schema = "auth";

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<SavedFilter> SavedFilters => Set<SavedFilter>();
    public DbSet<FavoriteReport> FavoriteReports => Set<FavoriteReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        builder.Entity<AppUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(100);
            e.Property(u => u.DepartmentCode).HasMaxLength(16);
        });

        builder.Entity<AppRole>(e => e.Property(r => r.Description).HasMaxLength(200));

        builder.Entity<AuditEntry>(e =>
        {
            e.Property(a => a.UserName).HasMaxLength(AuditLog.UserNameMaxLength);
            e.Property(a => a.Action).HasMaxLength(32);
            e.Property(a => a.Detail).HasMaxLength(AuditLog.DetailMaxLength);
            e.Property(a => a.Ip).HasMaxLength(64);
            e.HasIndex(a => a.AtUtc);
        });

        // Dữ liệu cá nhân (contract v1.15 mục 17): xoá tài khoản thì xoá theo.
        builder.Entity<SavedFilter>(e =>
        {
            e.Property(f => f.Name).HasMaxLength(SavedFilterRules.NameMaxLength);
            e.Property(f => f.NameNormalized).HasMaxLength(SavedFilterRules.NameMaxLength).UseCollation("Latin1_General_100_BIN2");
            e.Property(f => f.PeriodType).HasMaxLength(16).IsUnicode(false);
            e.Property(f => f.Compare).HasMaxLength(8).IsUnicode(false);
            e.HasIndex(f => new { f.UserId, f.NameNormalized }).IsUnique();
            e.HasOne<AppUser>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FavoriteReport>(e =>
        {
            e.HasKey(f => new { f.UserId, f.ReportId });
            e.Property(f => f.ReportId).HasMaxLength(64).IsUnicode(false);
            e.HasOne<AppUser>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
