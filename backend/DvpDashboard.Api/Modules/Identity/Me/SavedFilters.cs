using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Reporting.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Me;

/// <summary>
/// Luật của bộ lọc đã lưu (contract v1.15 mục 17.1). Chỉ kiểm định dạng và miền giá trị, KHÔNG kiểm theo dataStart/dataEnd:
/// dữ liệu đổi theo thời gian, kỳ ngoài dữ liệu lúc áp để <c>/api/dashboard</c> trả 400 như thường.
/// </summary>
public static class SavedFilterRules
{
    public const int NameMaxLength = 60;
    public const int MaxPerUser = 20;

    /// <summary>9 kiểu của contract mục 15.1; <c>realtime</c>, <c>shift</c> đang phát triển nên không lưu được.</summary>
    public static readonly FrozenSet<string> PeriodTypes =
        new[] { "month", "quarter", "year", "week", "day", "mtd", "qtd", "ytd", "custom" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Thứ tự của GET: theo tên, không phân biệt hoa thường, văn hoá vi-VN.</summary>
    public static readonly StringComparer NameOrder = StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), ignoreCase: true);

    public sealed record Valid(string Name, string NameKey, string PeriodType, string Compare, bool Latest,
        int? Year, int? Index, DateOnly? Date, DateOnly? From, DateOnly? To);

    /// <summary>Khoá so trùng tên: đã trim + NFC, viết hoa invariant (so Ordinal, cột BIN2).</summary>
    public static string NameKey(string name) => name.ToUpperInvariant();

    public static Result<Valid> Validate(SavedFilterRequest? body)
    {
        var errors = new Dictionary<string, string[]>();

        var name = NormalizeName(body?.Name);
        if (name is null) errors["name"] = ["Tên bộ lọc có ký tự không hợp lệ."];
        else if (name.Length is < 1 or > NameMaxLength) errors["name"] = [$"Tên bộ lọc dài 1–{NameMaxLength} ký tự."];

        var type = body?.PeriodType;
        var typeOk = type is not null && PeriodTypes.Contains(type);
        if (!typeOk)
            errors["periodType"] = [type is "realtime" or "shift"
                ? "Kỳ realtime và theo ca đang phát triển, chưa lưu được."
                : "Kiểu kỳ phải là một trong: " + string.Join(", ", PeriodTypes.Order(StringComparer.Ordinal)) + "."];

        var compare = body?.Compare;
        if (compare is not ("prev" or "yoy"))
            errors["compare"] = ["Chế độ so sánh phải là 'prev' (kỳ trước) hoặc 'yoy' (cùng kỳ năm trước)."];
        else if (type == "ytd" && compare == "prev")
            errors["compare"] = ["Lũy kế năm chỉ so được với cùng kỳ năm trước."];

        if (body?.Latest is not { } latest)
        {
            errors["latest"] = ["Chọn có luôn lấy kỳ mới nhất hay không."];
            return ApiError.Validation(errors);
        }
        if (!typeOk) return ApiError.Validation(errors);

        int? year = null, index = null;
        DateOnly? date = null, from = null, to = null;
        if (latest)
        {
            if (type == "custom")
                errors["latest"] = ["Khoảng tuỳ chọn không có 'luôn lấy kỳ mới nhất': lưu đúng ngày bắt đầu và kết thúc."];
            else if (body.Year is not null || body.Index is not null || Present(body.Date) || Present(body.From) || Present(body.To))
                errors["latest"] = ["Đã chọn luôn lấy kỳ mới nhất thì không lưu năm, kỳ hay ngày."];
        }
        else
        {
            switch (type)
            {
                case "month": (year, index) = YearIndex(body, 12, "Tháng phải từ 1 đến 12.", errors); break;
                case "quarter": (year, index) = YearIndex(body, 4, "Quý phải từ 1 đến 4.", errors); break;
                case "week": (year, index) = YearIndex(body, 53, "Tuần phải từ 1 đến 53.", errors); break;
                case "year": year = Year(body.Year, errors); break;
                case "custom":
                    from = Day(body.From, "from", "Ngày bắt đầu", errors);
                    to = Day(body.To, "to", "Ngày kết thúc", errors);
                    if (from is { } f && to is { } t)
                    {
                        if (f > t) errors["to"] = ["Ngày kết thúc phải từ ngày bắt đầu trở đi."];
                        else if (t.DayNumber - f.DayNumber + 1 > ReportingLimits.MaxCustomDays)
                            errors["to"] = [$"Khoảng tuỳ chọn dài tối đa {ReportingLimits.MaxCustomDays} ngày."];
                    }
                    break;
                default: date = Day(body.Date, "date", "Ngày", errors); break; // day, mtd, qtd, ytd
            }
        }

        if (errors.Count > 0) return ApiError.Validation(errors);
        return new Valid(name!, NameKey(name!), type!, compare!, latest, year, index, date, from, to);
    }

    public static SavedFilterDto ToDto(SavedFilter f) => new(
        f.Id, f.Name, f.PeriodType, f.Compare, f.Latest, f.Year, f.Index, Iso(f.Date), Iso(f.From), Iso(f.To), IsoTime.Utc(f.CreatedAtUtc));

    public static void Apply(SavedFilter f, Valid v)
    {
        f.Name = v.Name;
        f.NameNormalized = v.NameKey;
        f.PeriodType = v.PeriodType;
        f.Compare = v.Compare;
        f.Latest = v.Latest;
        f.Year = v.Year;
        f.Index = v.Index;
        f.Date = v.Date;
        f.From = v.From;
        f.To = v.To;
    }

    /// <summary>Trim rồi NFC, để "Tháng" gõ dạng tổ hợp và dạng dựng sẵn là một tên. Null khi chuỗi không phải Unicode hợp lệ.</summary>
    private static string? NormalizeName(string? raw)
    {
        try
        {
            return (raw ?? "").Trim().Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return null; // Nửa cặp surrogate lẻ (JSON "\ud800"): Normalize ném, không để thành 500.
        }
    }

    private static bool Present(string? raw) => !string.IsNullOrWhiteSpace(raw);

    private static string? Iso(DateOnly? d) => d?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static int? Year(int? year, Dictionary<string, string[]> errors)
    {
        if (year is null) errors["year"] = ["Thiếu năm."];
        else if (year is < 1 or > 9999) errors["year"] = ["Năm không hợp lệ."];
        return year;
    }

    private static (int?, int?) YearIndex(SavedFilterRequest body, int max, string message, Dictionary<string, string[]> errors)
    {
        var year = Year(body.Year, errors);
        if (body.Index is null) errors["index"] = ["Thiếu kỳ."];
        else if (body.Index < 1 || body.Index > max) errors["index"] = [message];
        return (year, body.Index);
    }

    private static DateOnly? Day(string? raw, string field, string label, Dictionary<string, string[]> errors)
    {
        if (!Present(raw))
        {
            errors[field] = [$"Thiếu {char.ToLowerInvariant(label[0])}{label[1..]}."];
            return null;
        }
        if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return day;
        errors[field] = [$"{label} không hợp lệ, phải có dạng yyyy-MM-dd."];
        return null;
    }

    internal static ApiError NotFound() => ApiError.NotFound("Không tìm thấy bộ lọc.");

    internal static ApiError NameTaken() => ApiError.Conflict("filter_name_taken", "Đã có bộ lọc cùng tên.");
}

/// <summary>Bộ lọc của tài khoản <paramref name="UserId"/>, theo tên (vi-VN, không phân biệt hoa thường).</summary>
public sealed record ListSavedFiltersQuery(string UserId) : IQuery<IReadOnlyList<SavedFilterDto>>;

public sealed class ListSavedFiltersHandler(AuthDbContext db) : IQueryHandler<ListSavedFiltersQuery, IReadOnlyList<SavedFilterDto>>
{
    public async ValueTask<IReadOnlyList<SavedFilterDto>> Handle(ListSavedFiltersQuery query, CancellationToken cancellationToken)
    {
        // Tối đa 20 dòng: sắp theo văn hoá vi-VN ở .NET (collation của DB không phải vi-VN). Cùng tên khác hoa thường không có (unique).
        var rows = await db.SavedFilters.AsNoTracking().Where(f => f.UserId == query.UserId).ToListAsync(cancellationToken);
        return rows.OrderBy(f => f.Name, SavedFilterRules.NameOrder).ThenBy(f => f.Id).Select(SavedFilterRules.ToDto).ToList();
    }
}

public sealed record CreateSavedFilterCommand(string UserId, SavedFilterRequest? Body) : ICommand<Result<SavedFilterDto>>;

public sealed class CreateSavedFilterHandler(AuthDbContext db, TimeProvider time) : ICommandHandler<CreateSavedFilterCommand, Result<SavedFilterDto>>
{
    public async ValueTask<Result<SavedFilterDto>> Handle(CreateSavedFilterCommand command, CancellationToken cancellationToken)
    {
        var valid = SavedFilterRules.Validate(command.Body);
        if (valid.Error is { } error) return error;
        var v = valid.Value!;

        await using var tx = await PersonalDataLock.BeginAsync(db, command.UserId, cancellationToken);
        var mine = db.SavedFilters.Where(f => f.UserId == command.UserId);
        if (await mine.CountAsync(cancellationToken) >= SavedFilterRules.MaxPerUser)
            return ApiError.Conflict("filter_limit", $"Mỗi tài khoản lưu tối đa {SavedFilterRules.MaxPerUser} bộ lọc. Xoá bớt rồi lưu lại.");
        if (await mine.AnyAsync(f => f.NameNormalized == v.NameKey, cancellationToken))
            return SavedFilterRules.NameTaken();

        var filter = new SavedFilter { UserId = command.UserId, CreatedAtUtc = time.GetUtcNow().UtcDateTime };
        SavedFilterRules.Apply(filter, v);
        db.SavedFilters.Add(filter);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return SavedFilterRules.ToDto(filter);
    }
}

/// <summary>Ghi đè cả bộ lọc (tên và kỳ); giữ <c>createdAt</c>. Bộ lọc của người khác trả 404 như không có.</summary>
public sealed record UpdateSavedFilterCommand(string UserId, int Id, SavedFilterRequest? Body) : ICommand<Result<SavedFilterDto>>;

public sealed class UpdateSavedFilterHandler(AuthDbContext db) : ICommandHandler<UpdateSavedFilterCommand, Result<SavedFilterDto>>
{
    public async ValueTask<Result<SavedFilterDto>> Handle(UpdateSavedFilterCommand command, CancellationToken cancellationToken)
    {
        await using var tx = await PersonalDataLock.BeginAsync(db, command.UserId, cancellationToken);
        // Thứ tự lỗi theo contract 17.1: 404 → 400 → 409.
        var filter = await db.SavedFilters.FirstOrDefaultAsync(f => f.Id == command.Id && f.UserId == command.UserId, cancellationToken);
        if (filter is null) return SavedFilterRules.NotFound();
        var valid = SavedFilterRules.Validate(command.Body);
        if (valid.Error is { } error) return error;
        var v = valid.Value!;
        if (await db.SavedFilters.AnyAsync(f => f.UserId == command.UserId && f.Id != command.Id && f.NameNormalized == v.NameKey, cancellationToken))
            return SavedFilterRules.NameTaken();

        SavedFilterRules.Apply(filter, v);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return SavedFilterRules.ToDto(filter);
    }
}

/// <summary>Xoá 1 bộ lọc của chính mình. Không có, đã xoá, hoặc của người khác: cùng 404.</summary>
public sealed record DeleteSavedFilterCommand(string UserId, int Id) : ICommand<Result<Unit>>;

public sealed class DeleteSavedFilterHandler(AuthDbContext db) : ICommandHandler<DeleteSavedFilterCommand, Result<Unit>>
{
    public async ValueTask<Result<Unit>> Handle(DeleteSavedFilterCommand command, CancellationToken cancellationToken)
    {
        // Cùng khoá với PUT: không có khoá thì PUT đọc thấy dòng, DELETE xoá trước lúc PUT ghi, PUT ra 500 thay vì 404.
        await using var tx = await PersonalDataLock.BeginAsync(db, command.UserId, cancellationToken);
        var deleted = await db.SavedFilters.Where(f => f.Id == command.Id && f.UserId == command.UserId).ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0) return SavedFilterRules.NotFound();
        await tx.CommitAsync(cancellationToken);
        return Unit.Value;
    }
}
