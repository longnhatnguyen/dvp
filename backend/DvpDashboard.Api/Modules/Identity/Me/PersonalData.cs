using DvpDashboard.Api.Modules.Identity.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DvpDashboard.Api.Modules.Identity.Me;

/// <summary>Bộ lọc đã lưu (contract v1.15 mục 17.1). Thuộc đúng 1 tài khoản, xoá theo tài khoản (cascade).</summary>
public sealed class SavedFilter
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";

    /// <summary>Đã trim và chuẩn hoá Unicode NFC.</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// <see cref="Name"/> viết hoa (invariant): khoá unique theo tài khoản. Cột dùng collation BIN2 để DB so đúng như code (Ordinal);
    /// collation mặc định CI còn coi chữ toàn-độ-rộng bằng chữ thường, DB sẽ chặn trùng mà code không biết (500 thay vì 409).
    /// </summary>
    public string NameNormalized { get; set; } = "";

    public string PeriodType { get; set; } = "";
    public string Compare { get; set; } = "";
    public bool Latest { get; set; }
    public int? Year { get; set; }
    public int? Index { get; set; }
    public DateOnly? Date { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    /// <summary>Giờ UTC.</summary>
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Một báo cáo yêu thích (contract v1.15 mục 17.2). Khoá chính (UserId, ReportId): mỗi id 1 lần.</summary>
public sealed class FavoriteReport
{
    public string UserId { get; set; } = "";
    public string ReportId { get; set; } = "";
    public int SortOrder { get; set; }
}

/// <summary>
/// Transaction ghi dữ liệu cá nhân của 1 tài khoản: READ COMMITTED rồi lấy khoá ứng dụng theo tài khoản (<c>sp_getapplock</c>,
/// nhả khi commit/rollback). Hai lần lưu cùng lúc của cùng người (2 tab) chạy lần lượt: không vượt 20 bộ lọc, không trùng tên, PUT yêu thích
/// không trộn danh sách của nhau. Người khác nhau không chờ nhau. Cùng cách với <see cref="AdminWriteLock"/>.
/// </summary>
internal static class PersonalDataLock
{
    private const int TimeoutMilliseconds = 20_000;

    public static async Task<IDbContextTransaction> BeginAsync(AuthDbContext db, string userId, CancellationToken ct)
    {
        var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        try
        {
            var resource = "dvp:me:" + userId;
            await db.Database.ExecuteSqlAsync(
                $"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {TimeoutMilliseconds};
                IF @result < 0 THROW 51001, N'Không lấy được khoá dữ liệu cá nhân (sp_getapplock).', 1;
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
