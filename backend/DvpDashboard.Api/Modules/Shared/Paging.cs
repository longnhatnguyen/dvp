using System.Globalization;

namespace DvpDashboard.Api.Modules.Shared;

/// <summary>Một trang của danh sách dài (contract v1.6 mục 14). <c>Total</c> là số dòng sau khi lọc.</summary>
public interface IPage<out T>
{
    IReadOnlyList<T> Items { get; }
    int Total { get; }
    int Page { get; }
    int PageSize { get; }
}

public sealed record PageDto<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize) : IPage<T>;

/// <summary>Trường sắp xếp được phép của 1 endpoint, kèm chiều mặc định khi không gửi <c>dir</c>.</summary>
public sealed record SortField(string Name, bool DescendingByDefault = false);

/// <summary>
/// <c>page</c>, <c>pageSize</c>, <c>sort</c>, <c>dir</c> đã kiểm (contract v1.6 mục 14). Nhận dạng chuỗi như trên query string,
/// sai thì ghi lỗi vào đúng trường để endpoint trả 400 <c>validation</c>.
/// </summary>
public sealed record PageRequest(int Page, int PageSize, string Sort, bool Descending)
{
    public const int MaxPageSize = 100;

    /// <summary>Tính bằng long: page lớn (vd 2147483647) nhân pageSize tràn int, ra số âm và trả nhầm trang 1.</summary>
    public long Skip => (long)(Page - 1) * PageSize;

    /// <summary>Trang nằm sau dòng cuối: trả rỗng mà không truy vấn, và không đưa <see cref="Skip"/> quá int vào SQL.</summary>
    public bool IsBeyond(int total) => Skip >= total;

    public static PageRequest Parse(
        string? page, string? pageSize, string? sort, string? dir, int defaultPageSize, IReadOnlyList<SortField> sorts,
        IDictionary<string, string[]> errors)
    {
        var pageNumber = ParseInt(page, 1, 1, int.MaxValue, "page", "Trang phải là số nguyên từ 1 trở lên.", errors);
        var size = ParseInt(pageSize, defaultPageSize, 1, MaxPageSize, "pageSize", $"Số dòng mỗi trang phải từ 1 đến {MaxPageSize}.", errors);

        var field = sorts[0];
        if (!string.IsNullOrWhiteSpace(sort))
        {
            // Khớp đúng tên (camelCase như contract): tên lạ là lỗi, không âm thầm quay về mặc định.
            if (sorts.FirstOrDefault(s => s.Name == sort.Trim()) is { } found) field = found;
            else errors["sort"] = [$"Chỉ sắp xếp được theo: {string.Join(", ", sorts.Select(s => s.Name))}."];
        }

        var descending = field.DescendingByDefault;
        if (!string.IsNullOrWhiteSpace(dir))
        {
            switch (dir.Trim())
            {
                case "asc": descending = false; break;
                case "desc": descending = true; break;
                default: errors["dir"] = ["Chiều sắp xếp phải là 'asc' hoặc 'desc'."]; break;
            }
        }
        return new PageRequest(pageNumber, size, field.Name, descending);
    }

    private static int ParseInt(string? raw, int fallback, int min, int max, string field, string message, IDictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max) return value;
        errors[field] = [message];
        return fallback;
    }
}
