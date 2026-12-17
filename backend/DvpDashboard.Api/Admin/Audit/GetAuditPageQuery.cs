using System.Globalization;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin.Audit;

/// <summary>
/// Nhật ký, mới nhất trước. from/to tính theo ngày giờ Việt Nam (UTC+7), lấy cả 2 đầu, mặc định 7 ngày gần nhất.
/// user: chứa chuỗi, không phân biệt hoa thường. action: khớp đúng hoặc khớp tiền tố trước dấu chấm.
/// Phân trang, sắp xếp theo quy ước chung (contract v1.6 mục 14). Tham số nhận dạng chuỗi như trên query string, kiểm ở handler
/// để lỗi ra đúng trường.
/// </summary>
public sealed record GetAuditPageQuery(
    string? From, string? To, string? User, string? Action, string? Page, string? PageSize, string? Sort = null, string? Dir = null)
    : IQuery<Result<AuditPageDto>>;

public sealed class GetAuditPageHandler(AuthDbContext db) : IQueryHandler<GetAuditPageQuery, Result<AuditPageDto>>
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private const int MaxAuditDays = 366;

    /// <summary>Trường đầu là mặc định. Mới nhất trước.</summary>
    private static readonly SortField[] Sorts = [new("at", DescendingByDefault: true), new("userName"), new("action")];

    public async ValueTask<Result<AuditPageDto>> Handle(GetAuditPageQuery query, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var fromDate = ParseDate(query.From, "from", errors);
        var toDate = ParseDate(query.To, "to", errors);
        var paging = PageRequest.Parse(query.Page, query.PageSize, query.Sort, query.Dir, 50, Sorts, errors);
        var end = toDate ?? DateOnly.FromDateTime(DateTime.UtcNow + VietnamOffset);
        var start = fromDate ?? DateOnly.FromDayNumber(Math.Max(0, end.DayNumber - 6)); // to=0001-01-01 không được làm tràn
        if (!errors.ContainsKey("from") && !errors.ContainsKey("to"))
        {
            // Giới hạn khoảng ngày: tránh tràn khi đổi múi giờ (0001-01-01, 9999-12-31) và truy vấn quét cả bảng.
            if (start.Year < 2000 || end.Year > 2100) errors["from"] = ["Ngày phải nằm trong khoảng năm 2000–2100."];
            else if (start > end) errors["from"] = ["Ngày bắt đầu phải trước hoặc bằng ngày kết thúc."];
            else if (end.DayNumber - start.DayNumber + 1 > MaxAuditDays) errors["to"] = [$"Khoảng ngày tối đa {MaxAuditDays} ngày."];
        }
        if (errors.Count > 0) return ApiError.Validation(errors);

        var fromUtc = start.ToDateTime(TimeOnly.MinValue) - VietnamOffset;
        var toUtcExclusive = end.AddDays(1).ToDateTime(TimeOnly.MinValue) - VietnamOffset;
        var entries = db.AuditEntries.AsNoTracking().Where(e => e.AtUtc >= fromUtc && e.AtUtc < toUtcExclusive);
        if (!string.IsNullOrWhiteSpace(query.User))
        {
            var term = query.User.Trim().ToLowerInvariant();
            entries = entries.Where(e => e.UserName.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var exact = query.Action.Trim();
            var prefix = exact + ".";
            entries = entries.Where(e => e.Action == exact || e.Action.StartsWith(prefix));
        }

        var total = await entries.CountAsync(cancellationToken);
        if (paging.IsBeyond(total)) return new AuditPageDto([], total, paging.Page, paging.PageSize);
        var rows = await Ordered(entries, paging)
            .Skip((int)paging.Skip).Take(paging.PageSize)
            .Select(e => new { e.AtUtc, e.UserName, e.Action, e.Detail, e.Ip })
            .ToListAsync(cancellationToken);
        return new AuditPageDto(rows.Select(e => new AuditDto(IsoTime.Utc(e.AtUtc), e.UserName, e.Action, e.Detail, e.Ip)).ToList(),
            total, paging.Page, paging.PageSize);
    }

    /// <summary>Cùng giá trị sắp thì mới nhất trước (theo Id): chuyển trang không lặp hay sót dòng.</summary>
    private static IQueryable<AuditEntry> Ordered(IQueryable<AuditEntry> entries, PageRequest paging)
    {
        var ordered = (paging.Sort, paging.Descending) switch
        {
            ("userName", false) => entries.OrderBy(e => e.UserName),
            ("userName", true) => entries.OrderByDescending(e => e.UserName),
            ("action", false) => entries.OrderBy(e => e.Action),
            ("action", true) => entries.OrderByDescending(e => e.Action),
            (_, false) => entries.OrderBy(e => e.AtUtc),
            _ => entries.OrderByDescending(e => e.AtUtc),
        };
        return paging.Sort switch
        {
            "at" when !paging.Descending => ordered.ThenBy(e => e.Id),
            "at" => ordered.ThenByDescending(e => e.Id),
            _ => ordered.ThenByDescending(e => e.AtUtc).ThenByDescending(e => e.Id),
        };
    }

    private static DateOnly? ParseDate(string? raw, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        errors[field] = ["Ngày phải có dạng yyyy-MM-dd."];
        return null;
    }
}
