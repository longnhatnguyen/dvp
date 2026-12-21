using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Me;

/// <summary>Luật của báo cáo yêu thích (contract v1.15 mục 17.2).</summary>
public static class FavoriteRules
{
    /// <summary>
    /// Tính trên mảng gửi lên, trước khi gộp trùng: danh mục hiện chỉ có khoảng 20 id hợp lệ, nên đếm sau khi gộp thì giới hạn không bao giờ
    /// chạm được. Đếm trước khi gộp cho hành vi rõ ràng (gửi quá 50 mục là 400) và test 51 id chạm được giới hạn. Không phải chặn body lớn:
    /// body đã đọc hết trước bước này, giới hạn kích thước thật là của Kestrel (30 MB).
    /// </summary>
    public const int MaxItems = 50;

    /// <summary>
    /// Id báo cáo ở màn gốc và <c>ov_*</c>; không nhận <c>*_summary</c> (danh mục đã loại), id lạ, sai hoa thường, khoảng trắng: so Ordinal,
    /// không trim.
    /// </summary>
    public static bool IsReport(string id) => PermissionCatalog.Report(id) is not null;
}

/// <summary>Yêu thích của tài khoản <paramref name="UserId"/> theo thứ tự đã xếp.</summary>
public sealed record GetFavoritesQuery(string UserId) : IQuery<FavoritesDto>;

public sealed class GetFavoritesHandler(AuthDbContext db) : IQueryHandler<GetFavoritesQuery, FavoritesDto>
{
    public async ValueTask<FavoritesDto> Handle(GetFavoritesQuery query, CancellationToken cancellationToken)
    {
        var ids = await db.FavoriteReports.AsNoTracking()
            .Where(f => f.UserId == query.UserId)
            .OrderBy(f => f.SortOrder)
            .Select(f => f.ReportId)
            .ToListAsync(cancellationToken);
        // Bỏ id đã rời danh mục (báo cáo bị gỡ ở bản sau): nếu trả về, FE gửi lại nguyên danh sách khi PUT sẽ nhận 400 mãi,
        // người dùng không sửa được yêu thích nữa.
        return new FavoritesDto(ids.Where(FavoriteRules.IsReport).ToList());
    }
}

/// <summary>Ghi thay cả danh sách (thêm, bỏ, đổi thứ tự). Trùng id giữ lần đầu.</summary>
public sealed record ReplaceFavoritesCommand(string UserId, FavoritesRequest? Body) : ICommand<Result<FavoritesDto>>;

public sealed class ReplaceFavoritesHandler(AuthDbContext db) : ICommandHandler<ReplaceFavoritesCommand, Result<FavoritesDto>>
{
    public async ValueTask<Result<FavoritesDto>> Handle(ReplaceFavoritesCommand command, CancellationToken cancellationToken)
    {
        if (command.Body?.ReportIds is not { } raw)
            return ApiError.Validation("reportIds", "Thiếu danh sách báo cáo yêu thích.");
        if (raw.Count > FavoriteRules.MaxItems)
            return ApiError.Validation("reportIds", $"Tối đa {FavoriteRules.MaxItems} báo cáo yêu thích.");
        for (var i = 0; i < raw.Count; i++)
        {
            if (raw[i] is not { } id || !FavoriteRules.IsReport(id))
                return ApiError.Validation("reportIds", $"Mục thứ {i + 1} không phải báo cáo có trong danh mục.");
        }
        var ids = raw.Select(id => id!).Distinct(StringComparer.Ordinal).ToList();

        await using var tx = await PersonalDataLock.BeginAsync(db, command.UserId, cancellationToken);
        await db.FavoriteReports.Where(f => f.UserId == command.UserId).ExecuteDeleteAsync(cancellationToken);
        db.FavoriteReports.AddRange(ids.Select((id, i) => new FavoriteReport { UserId = command.UserId, ReportId = id, SortOrder = i }));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new FavoritesDto(ids);
    }
}
