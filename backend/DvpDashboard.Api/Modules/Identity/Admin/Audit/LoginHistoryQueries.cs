using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Audit;

/// <summary>Lịch sử đăng nhập (contract v1.16 mục 18.2): 4 action của nhật ký và tên kết quả tương ứng.</summary>
internal static class LoginHistory
{
    /// <summary>Kết quả → action. Thứ tự là thứ tự liệt kê trong thông báo lỗi.</summary>
    public static readonly IReadOnlyList<(string Result, string Action)> Results =
    [
        ("success", "login.success"),
        ("failure", "login.failure"),
        ("locked", "login.locked"),
        ("logout", "logout"),
    ];

    public static readonly string[] Actions = Results.Select(r => r.Action).ToArray();

    public static string ResultOf(string action) => Results.FirstOrDefault(r => r.Action == action).Result ?? action;

    public static LoginHistoryDto From(AuditDto a) => new(a.At, a.UserName, ResultOf(a.Action), a.Ip, a.UserAgent, a.Detail);
}

/// <summary>
/// Lịch sử đăng nhập cho quản trị (quyền admin:audit): như nhật ký mục 7 (from, to, user, page, pageSize, sort, dir; cùng mặc định, cùng lỗi),
/// chỉ lấy 4 action đăng nhập/đăng xuất, lọc thêm theo <c>result</c> (nhiều mục cách bằng dấu phẩy). Dùng lại đúng truy vấn nhật ký.
/// </summary>
public sealed record GetLoginHistoryQuery(
    string? From, string? To, string? User, string? Result, string? Page, string? PageSize, string? Sort = null, string? Dir = null)
    : IQuery<Result<PageDto<LoginHistoryDto>>>;

public sealed class GetLoginHistoryHandler(AuthDbContext db) : IQueryHandler<GetLoginHistoryQuery, Result<PageDto<LoginHistoryDto>>>
{
    public async ValueTask<Result<PageDto<LoginHistoryDto>>> Handle(GetLoginHistoryQuery query, CancellationToken cancellationToken)
    {
        var requested = (query.Result ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.Ordinal).ToList();
        var unknown = requested.Where(r => LoginHistory.Results.All(x => x.Result != r)).ToList();
        if (unknown.Count > 0)
            return ApiError.Validation("result",
                $"Kết quả không hợp lệ: {string.Join(", ", unknown)}. Chỉ nhận: {string.Join(", ", LoginHistory.Results.Select(r => r.Result))}.");
        var actions = requested.Count == 0
            ? LoginHistory.Actions
            : LoginHistory.Results.Where(r => requested.Contains(r.Result)).Select(r => r.Action).ToArray();

        var page = await new GetAuditPageHandler(db).Handle(new GetAuditPageQuery(query.From, query.To, query.User, string.Join(',', actions),
            query.Page, query.PageSize, query.Sort, query.Dir), cancellationToken);
        if (page.Error is { } error) return error;
        var value = page.Value!;
        return new PageDto<LoginHistoryDto>(value.Items.Select(LoginHistory.From).ToList(), value.Total, value.Page, value.PageSize);
    }
}

/// <summary>
/// Lịch sử đăng nhập của chính người đang đăng nhập: khớp đúng tên đăng nhập (không phân biệt hoa thường), gồm cả lần đăng nhập sai bằng
/// tên mình; 90 ngày gần nhất, mới nhất trước. Không nhận tham số <c>user</c>: tên lấy từ phiên.
/// </summary>
public sealed record GetMyLoginHistoryQuery(string UserName, string? Page, string? PageSize) : IQuery<Result<PageDto<LoginHistoryDto>>>;

public sealed class GetMyLoginHistoryHandler(AuthDbContext db, TimeProvider time) : IQueryHandler<GetMyLoginHistoryQuery, Result<PageDto<LoginHistoryDto>>>
{
    public const int Days = 90;
    private static readonly SortField[] Sorts = [new("at", DescendingByDefault: true)];

    public async ValueTask<Result<PageDto<LoginHistoryDto>>> Handle(GetMyLoginHistoryQuery query, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var paging = PageRequest.Parse(query.Page, query.PageSize, null, null, 20, Sorts, errors);
        if (errors.Count > 0) return ApiError.Validation(errors);

        var since = time.GetUtcNow().UtcDateTime.AddDays(-Days);
        var name = query.UserName.ToUpperInvariant();
        var actions = LoginHistory.Actions;
        // ToUpper ở cả hai phía: không phụ thuộc collation của DB. Tên rỗng (không thể xảy ra khi đã đăng nhập) không khớp dòng nào có tên.
        var entries = db.AuditEntries.AsNoTracking()
            .Where(e => e.AtUtc >= since && actions.Contains(e.Action) && e.UserName.ToUpper() == name);
        var total = await entries.CountAsync(cancellationToken);
        if (paging.IsBeyond(total)) return new PageDto<LoginHistoryDto>([], total, paging.Page, paging.PageSize);
        var rows = await entries.OrderByDescending(e => e.AtUtc).ThenByDescending(e => e.Id)
            .Skip((int)paging.Skip).Take(paging.PageSize)
            .Select(e => new { e.AtUtc, e.UserName, e.Action, e.Ip, e.UserAgent, e.Detail })
            .ToListAsync(cancellationToken);
        return new PageDto<LoginHistoryDto>(
            rows.Select(e => new LoginHistoryDto(IsoTime.Utc(e.AtUtc), e.UserName, LoginHistory.ResultOf(e.Action), e.Ip, e.UserAgent, e.Detail)).ToList(),
            total, paging.Page, paging.PageSize);
    }
}
