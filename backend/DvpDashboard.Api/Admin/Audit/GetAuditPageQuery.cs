using System.Globalization;
using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Contracts;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Admin.Audit;

/// <summary>
/// Nhật ký, mới nhất trước. from/to tính theo ngày giờ Việt Nam (UTC+7), lấy cả 2 đầu, mặc định 7 ngày gần nhất.
/// user: chứa chuỗi, không phân biệt hoa thường. action: khớp đúng hoặc khớp tiền tố trước dấu chấm.
/// Tham số nhận dạng chuỗi như trên query string, kiểm ở handler để lỗi ra đúng trường.
/// </summary>
public sealed record GetAuditPageQuery(string? From, string? To, string? User, string? Action, string? Page, string? PageSize)
    : IQuery<Result<AuditPageDto>>;

public sealed class GetAuditPageHandler(AuthDbContext db) : IQueryHandler<GetAuditPageQuery, Result<AuditPageDto>>
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private const int MaxAuditDays = 366;

    public async ValueTask<Result<AuditPageDto>> Handle(GetAuditPageQuery query, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var fromDate = ParseDate(query.From, "from", errors);
        var toDate = ParseDate(query.To, "to", errors);
        var pageNumber = ParseInt(query.Page, 1, 1, int.MaxValue, "page", "Trang phải là số nguyên từ 1 trở lên.", errors);
        var size = ParseInt(query.PageSize, 50, 1, 100, "pageSize", "Số dòng mỗi trang phải từ 1 đến 100.", errors);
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

        var total = await entries.CountAsync();
        // Tính bằng long: page lớn (vd 2147483647) nhân pageSize tràn int, ra số âm và trả nhầm trang 1.
        var skip = (long)(pageNumber - 1) * size;
        if (skip >= total) return new AuditPageDto([], total);
        var rows = await entries
            .OrderByDescending(e => e.AtUtc).ThenByDescending(e => e.Id)
            .Skip((int)skip).Take(size)
            .Select(e => new { e.AtUtc, e.UserName, e.Action, e.Detail, e.Ip })
            .ToListAsync();
        return new AuditPageDto(rows.Select(e => new AuditDto(IsoTime.Utc(e.AtUtc), e.UserName, e.Action, e.Detail, e.Ip)).ToList(), total);
    }

    private static DateOnly? ParseDate(string? raw, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        errors[field] = ["Ngày phải có dạng yyyy-MM-dd."];
        return null;
    }

    private static int ParseInt(string? raw, int fallback, int min, int max, string field, string message, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max) return value;
        errors[field] = [message];
        return fallback;
    }
}
