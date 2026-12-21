using Microsoft.EntityFrameworkCore;


namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>Cài đặt bảo mật đang áp dụng (contract v1.16 mục 18.1). <see cref="Default"/> bằng giá trị trước v1.16.</summary>
public sealed record SecuritySettings(
    int SessionMinutes, bool SlidingSession, int LockoutAttempts, int LockoutMinutes,
    DateTime? UpdatedAtUtc, string? UpdatedBy, string ConcurrencyStamp)
{
    public const int MinSessionMinutes = 15, MaxSessionMinutes = 480;
    public const int MinLockoutAttempts = 3, MaxLockoutAttempts = 10;
    public const int MinLockoutMinutes = 5, MaxLockoutMinutes = 60;

    /// <summary>
    /// Stamp khi DB chưa có dòng cài đặt: form mở lúc đó gửi lại đúng giá trị này. Người lưu đầu tiên tạo dòng với stamp mới,
    /// nên người thứ hai (cùng form cũ) nhận 409 như mọi lần sửa chồng.
    /// </summary>
    public const string DefaultStamp = "00000000-0000-0000-0000-000000000000";

    public static readonly SecuritySettings Default = new(60, true, 5, 15, null, null, DefaultStamp);

    public TimeSpan Session => TimeSpan.FromMinutes(SessionMinutes);
    public TimeSpan Lockout => TimeSpan.FromMinutes(LockoutMinutes);

    public static SecuritySettings From(SecuritySettingsRecord row) => new(
        row.SessionMinutes, row.SlidingSession, row.LockoutAttempts, row.LockoutMinutes, row.UpdatedAtUtc, row.UpdatedBy, row.ConcurrencyStamp);
}

/// <summary>
/// Đọc cài đặt bảo mật có cache trong tiến trình (API chạy 1 instance). Mỗi request đăng nhập, cấp cookie, nhập sai mật khẩu đều cần
/// giá trị này nên không đọc DB mỗi lần. PUT gọi <see cref="Invalidate"/> ngay sau commit.
/// Singleton: mở scope riêng để lấy AuthDbContext (scoped), không giữ DbContext của request nào.
/// </summary>
public sealed class SecuritySettingsStore(IServiceScopeFactory scopes)
{
    /// <summary>Giá trị kèm phiên bản lúc bắt đầu đọc: lần đọc chồng với PUT mang phiên bản cũ nên không bao giờ được dùng lại.</summary>
    private sealed record Entry(int Version, SecuritySettings Value);

    private Entry? _cached;
    private int _version;

    public async ValueTask<SecuritySettings> GetAsync(CancellationToken ct = default)
    {
        var version = Volatile.Read(ref _version);
        if (Volatile.Read(ref _cached) is { } cached && cached.Version == version) return cached.Value;

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var row = await db.SecuritySettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SecuritySettingsRecord.SingletonId, ct);
        var value = row is null ? SecuritySettings.Default : SecuritySettings.From(row);
        Volatile.Write(ref _cached, new Entry(version, value));
        return value;
    }

    public void Invalidate() => Interlocked.Increment(ref _version);
}
