using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;


namespace DvpDashboard.Api.Modules.Identity.Admin;

/// <summary>Nhận dạng lỗi ghi DB cụ thể, để chỉ lỗi đó thành 409; lỗi khác vẫn ném ra (500) như mọi chỗ khác.</summary>
internal static class DbErrors
{
    /// <summary>
    /// Trùng khoá unique đúng chỉ mục hoặc ràng buộc <paramref name="name"/>: SQL Server 2601 (chỉ mục unique) hoặc 2627 (khoá chính,
    /// ràng buộc unique); message nêu tên chỉ mục/ràng buộc. Tên lấy từ migration: đổi tên chỉ mục thì phải sửa nơi gọi, không thì
    /// lỗi trùng thành 500 thay vì 409.
    /// </summary>
    public static bool IsUniqueViolation(DbUpdateException e, string name) =>
        e.InnerException is SqlException { Number: 2601 or 2627 } sql && sql.Message.Contains(name, StringComparison.Ordinal);
}

/// <summary>Làm sạch chuỗi nhập ở các màn quản trị v1.16 (contract mục 18: trim, bỏ ký tự điều khiển).</summary>
internal static class InputText
{
    /// <summary>
    /// Bỏ ký tự điều khiển và ký tự xuống dòng Unicode, trim, chuẩn NFC (cùng một tên gõ dạng tổ hợp hay dựng sẵn là một).
    /// Null khi chuỗi không phải Unicode hợp lệ (nửa cặp surrogate từ JSON "\ud800"): Normalize ném, không để thành 500.
    /// </summary>
    public static string? Clean(string? raw)
    {
        var sb = new StringBuilder((raw ?? "").Length);
        foreach (var c in raw ?? "")
        {
            if (char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
                continue;
            sb.Append(c);
        }
        try
        {
            return sb.ToString().Trim().Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Khoá so trùng tên không phân biệt hoa thường (so Ordinal trên chuỗi đã viết hoa invariant).</summary>
    public static string Key(string cleaned) => cleaned.ToUpperInvariant();

    /// <summary>Danh sách tên cho nhật ký, tối đa <paramref name="max"/> mục (nhật ký cắt ở 500 ký tự).</summary>
    public static string NameList(IEnumerable<string?> names, int max = 20)
    {
        var all = names.Select(n => n ?? "").Order(StringComparer.Ordinal).ToList();
        var shown = string.Join(", ", all.Take(max));
        return all.Count > max ? $"[{shown}, … và {all.Count - max} mục khác]" : $"[{shown}]";
    }
}

/// <summary>Luật chung của danh mục phòng ban và chức vụ (contract v1.16 mục 18.3, 18.4).</summary>
internal static partial class OrgCatalogRules
{
    public const int CodeMaxLength = 16;
    public const int NameMaxLength = 100;

    [GeneratedRegex("^[A-Z0-9_-]{2,16}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();

    /// <summary>Mã đã trim và viết hoa; null kèm lỗi <c>errors.code</c> khi sai dạng.</summary>
    public static string? Code(string? raw, Dictionary<string, string[]> errors)
    {
        var code = (InputText.Clean(raw) ?? "").ToUpperInvariant();
        if (CodePattern().IsMatch(code)) return code;
        errors["code"] = ["Mã dài 2–16 ký tự, chỉ gồm chữ cái không dấu, chữ số, dấu gạch dưới và gạch ngang."];
        return null;
    }

    /// <summary>Tên đã làm sạch; null kèm lỗi <c>errors.name</c> khi rỗng hoặc quá dài.</summary>
    public static string? Name(string? raw, Dictionary<string, string[]> errors)
    {
        var name = InputText.Clean(raw);
        if (name is { Length: >= 1 and <= NameMaxLength }) return name;
        errors["name"] = [$"Tên dài 1–{NameMaxLength} ký tự."];
        return null;
    }

    /// <summary>Mã trong URL của PUT: viết hoa như lúc tạo (mã luôn lưu chữ hoa).</summary>
    public static string RouteCode(string code) => code.Trim().ToUpperInvariant();
}

/// <summary>Luật của nhóm người dùng (contract v1.16 mục 18.5).</summary>
internal static class GroupRules
{
    public const int NameMaxLength = 64;
    public const int DescriptionMaxLength = 200;
    public const int MaxMembers = 500;
}
