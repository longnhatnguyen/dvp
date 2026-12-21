using DvpDashboard.Api.Modules.Identity.Admin;
using DvpDashboard.Api.Modules.Identity.Me;
using DvpDashboard.Api.Modules.Identity.Public;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>Tài khoản. Không xoá cứng, chỉ khoá (<see cref="IsDisabled"/>). Tên đăng nhập luôn là chữ thường.</summary>
public sealed class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";

    /// <summary>Mã phòng (contract mục 3), null nếu không thuộc phòng nào.</summary>
    public string? DepartmentCode { get; set; }

    /// <summary>Mã chức vụ (contract v1.16 mục 18.4), null nếu chưa gán. Không mang quyền.</summary>
    public string? PositionCode { get; set; }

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

    /// <summary>(v1.16) User-Agent của request, đã bỏ ký tự điều khiển, cắt <see cref="AuditLog.UserAgentMaxLength"/>; null khi không có request.</summary>
    public string? UserAgent { get; set; }
}

public sealed class AuthDbContext(DbContextOptions<AuthDbContext> options) : IdentityDbContext<AppUser, AppRole, string>(options)
{
    /// <summary>Schema riêng trong DB chung: tách quyền và sao lưu với số liệu cảng (schema port).</summary>
    public const string Schema = "auth";

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<SavedFilter> SavedFilters => Set<SavedFilter>();
    public DbSet<FavoriteReport> FavoriteReports => Set<FavoriteReport>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<UserGroup> Groups => Set<UserGroup>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<GroupRole> GroupRoles => Set<GroupRole>();
    public DbSet<SecuritySettingsRecord> SecuritySettings => Set<SecuritySettingsRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        builder.Entity<AppUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(100);
            e.Property(u => u.DepartmentCode).HasMaxLength(16);
            e.Property(u => u.PositionCode).HasMaxLength(16);
            e.HasOne<Position>().WithMany().HasForeignKey(u => u.PositionCode).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AppRole>(e => e.Property(r => r.Description).HasMaxLength(200));

        builder.Entity<AuditEntry>(e =>
        {
            e.Property(a => a.UserName).HasMaxLength(AuditLog.UserNameMaxLength);
            e.Property(a => a.Action).HasMaxLength(32);
            e.Property(a => a.Detail).HasMaxLength(AuditLog.DetailMaxLength);
            e.Property(a => a.Ip).HasMaxLength(64);
            e.Property(a => a.UserAgent).HasMaxLength(AuditLog.UserAgentMaxLength);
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

        // Quản trị bổ sung (contract v1.16 mục 18).
        builder.Entity<Position>(e =>
        {
            e.HasKey(p => p.Code);
            e.Property(p => p.Code).HasMaxLength(OrgCatalogRules.CodeMaxLength);
            e.Property(p => p.Name).HasMaxLength(OrgCatalogRules.NameMaxLength);
        });

        builder.Entity<UserGroup>(e =>
        {
            e.ToTable("Groups");
            e.Property(g => g.Id).HasMaxLength(36);
            e.Property(g => g.Name).HasMaxLength(GroupRules.NameMaxLength);
            e.Property(g => g.NameNormalized).HasMaxLength(GroupRules.NameMaxLength).UseCollation("Latin1_General_100_BIN2");
            e.Property(g => g.Description).HasMaxLength(GroupRules.DescriptionMaxLength);
            e.Property(g => g.ConcurrencyStamp).HasMaxLength(36).IsConcurrencyToken();
            e.HasIndex(g => g.NameNormalized).IsUnique();
        });

        // Xoá nhóm hoặc xoá tài khoản thì xoá thành viên theo. Vai trò thì không: xoá vai trò đang gắn nhóm trả 409 role_in_use trước.
        builder.Entity<GroupMember>(e =>
        {
            e.HasKey(m => new { m.GroupId, m.UserId });
            e.Property(m => m.GroupId).HasMaxLength(36);
            e.HasOne<UserGroup>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<AppUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(m => m.UserId);
        });

        builder.Entity<GroupRole>(e =>
        {
            e.HasKey(r => new { r.GroupId, r.RoleId });
            e.Property(r => r.GroupId).HasMaxLength(36);
            e.HasOne<UserGroup>().WithMany().HasForeignKey(r => r.GroupId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<AppRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(r => r.RoleId);
        });

        builder.Entity<SecuritySettingsRecord>(e =>
        {
            e.ToTable("SecuritySettings");
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.UpdatedBy).HasMaxLength(AuditLog.UserNameMaxLength);
            e.Property(s => s.ConcurrencyStamp).HasMaxLength(36).IsConcurrencyToken();
        });
    }
}
