using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DvpDashboard.Api.Auth;

/// <summary>
/// Transaction của mọi thao tác quản trị ghi tài khoản/vai trò: mở transaction READ COMMITTED rồi lấy ngay
/// khoá ứng dụng độc quyền <see cref="Resource"/> (<c>sp_getapplock</c>, nhả khi commit/rollback).
/// <para>
/// Vì sao không giữ Serializable như thời SQLite: trên SQLite, Serializable là <c>BEGIN IMMEDIATE</c>, khoá ghi cả DB, nên
/// các thao tác quản trị chạy tuần tự tuyệt đối. Trên SQL Server, Serializable chỉ khoá theo dải những dòng đã đọc:
/// hai transaction cùng đọc (khoá S) rồi cùng ghi sẽ deadlock, một bên nhận lỗi 1205 thành 500, và kiểm tra kiểu
/// "còn admin hệ thống nào khác" quét nhiều bảng nên dễ khoá chéo. Khoá ứng dụng lấy TRƯỚC mọi lệnh đọc cho lại đúng
/// ngữ nghĩa cũ (tuần tự hoá toàn bộ thao tác quản trị) mà không thể deadlock giữa chúng.
/// </para>
/// <para>
/// Điều kiện để bất biến (không leo quyền I1/I1-bis, không mất admin cuối) đúng: MỌI lệnh ghi vai trò, gán vai trò, cờ
/// <see cref="AppUser.PasswordIssuedByNonSystemAdmin"/>, <see cref="AppUser.IsDisabled"/> phải đi qua đây. Ngoại lệ có chủ đích: <c>EnableUserCommand</c> ghi <c>IsDisabled=false</c> ngoài khoá, vì mở khoá chỉ làm tăng số admin và đua với Disable trên cùng tài khoản đã bị ConcurrencyStamp chặn. Đường ghi khác
/// (đăng nhập, đổi mật khẩu) không chạm các cột đó và đã được ConcurrencyStamp của Identity bảo vệ.
/// Thêm thao tác quản trị mới mà quên dùng lớp này thì nó chen được vào giữa lúc kiểm và lúc ghi của thao tác khác.
/// </para>
/// </summary>
public static class AdminWriteLock
{
    public const string Resource = "dvp:admin-write";

    /// <summary>Chờ tối đa chừng này; quá hạn thì ném lỗi (500), như SQLite hết busy timeout trước đây.</summary>
    public const int TimeoutMilliseconds = 20_000; // < CommandTimeout mặc định 30 s, để nhánh THROW có cơ hội chạy

    public static async Task<IDbContextTransaction> BeginAsync(AuthDbContext db, CancellationToken ct = default)
    {
        var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        try
        {
            // sp_getapplock trả < 0 khi hết giờ chờ, bị chọn làm nạn nhân deadlock hoặc lỗi: chuyển thành exception.
            await db.Database.ExecuteSqlRawAsync(
                $"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = N'{Resource}', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {TimeoutMilliseconds};
                IF @result < 0 THROW 51000, 'Không lấy được khoá quản trị (sp_getapplock).', 1;
                """, ct);
            return tx;
        }
        catch
        {
            await tx.DisposeAsync();
            throw;
        }
    }
}
