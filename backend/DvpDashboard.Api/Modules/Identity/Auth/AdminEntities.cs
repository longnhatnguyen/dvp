

namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>Chức vụ (contract v1.16 mục 18.4). Chỉ để hiển thị và lọc, không mang quyền. Không xoá, chỉ ngừng dùng.</summary>
public sealed class Position
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// Nhóm người dùng (contract v1.16 mục 18.5): gói vai trò cho nhiều người. Không bao giờ mang vai trò có quyền admin:*
/// (409 group_admin_role, role_in_group): quyền quản trị chỉ đi qua vai trò gán thẳng.
/// </summary>
public sealed class UserGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";

    /// <summary>Khoá so trùng tên: đã làm sạch, viết hoa invariant; cột BIN2 có chỉ mục unique.</summary>
    public string NameNormalized { get; set; } = "";

    public string Description { get; set; } = "";
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString();
}

public sealed class GroupMember
{
    public string GroupId { get; set; } = "";
    public string UserId { get; set; } = "";
}

public sealed class GroupRole
{
    public string GroupId { get; set; } = "";
    public string RoleId { get; set; } = "";
}

/// <summary>
/// Cài đặt bảo mật (contract v1.16 mục 18.1), đúng 1 dòng (<see cref="SingletonId"/>). Chưa có dòng thì dùng
/// <see cref="SecuritySettings.Default"/>. Đọc qua <see cref="SecuritySettingsStore"/> (có cache), không đọc thẳng bảng.
/// </summary>
public sealed class SecuritySettingsRecord
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public int SessionMinutes { get; set; }
    public bool SlidingSession { get; set; }
    public int LockoutAttempts { get; set; }
    public int LockoutMinutes { get; set; }

    /// <summary>Giờ UTC.</summary>
    public DateTime UpdatedAtUtc { get; set; }

    public string UpdatedBy { get; set; } = "";
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString();
}
