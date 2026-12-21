using System.Globalization;
using System.Text;
using DvpDashboard.Api.Modules.Gate.Contracts;
using DvpDashboard.Api.Modules.Gate.Data;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Gate;

/// <summary>Luật dữ liệu lượt vào ra (contract v1.21 mục 22.1, 22.3, 22.4).</summary>
public static class GateRules
{
    /// <summary>Độ dài tối đa của số giấy (cột <c>IdNumber</c>): CCCD 12; CMND 9 hoặc 12 (v1.27).</summary>
    public const int IdNumberLength = 12;
    public const int CmndShortLength = 9;
    public const string Cccd = "CCCD";
    public const string Cmnd = "CMND";
    public const int FullNameMaxLength = 100;
    public const int NoteMaxLength = 500;
    public const int EditReasonMaxLength = 500;
    public const int DefaultDays = 30;
    public const int MaxDays = 366;
    public const string In = "in";
    public const string Out = "out";

    /// <summary>Ngày theo giờ Việt Nam như phần còn lại của app (TosRules.VietnamOffset); chép lại để Gate không phụ thuộc Ingestion.</summary>
    public static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static DateOnly TodayInVietnam(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime + VietnamOffset);

    /// <summary>Đầu ngày <paramref name="day"/> giờ Việt Nam, dưới dạng thời điểm UTC.</summary>
    public static DateTimeOffset StartUtc(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue) - VietnamOffset, TimeSpan.Zero);

    public static DateOnly DayInVietnam(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime + VietnamOffset);

    /// <summary>
    /// Số giấy theo loại (v1.27), sau khi bỏ khoảng trắng 2 đầu; null nếu sai. CCCD: đúng 12 chữ số. CMND: 9 hoặc 12 chữ số
    /// (CMND cấp 2012–2016 cũng 12 số, nên không suy ra loại giấy từ độ dài được). <paramref name="docType"/> null (chưa biết hoặc đã báo lỗi <c>docType</c>): 9 hoặc 12.
    /// </summary>
    public static string? IdNumber(string? raw, string? docType) =>
        raw?.Trim() is { } s && s.All(char.IsAsciiDigit)
            && (s.Length == IdNumberLength || (docType != Cccd && s.Length == CmndShortLength)) ? s : null;

    /// <summary>Số giấy cho tra cứu và <c>/passes/last</c>, không biết loại giấy: 9 hoặc 12 chữ số.</summary>
    public static string? AnyIdNumber(string? raw) => IdNumber(raw, docType: null);

    public static string IdNumberError(string docType) =>
        docType == Cmnd ? "Số CMND phải gồm 9 hoặc 12 chữ số." : "Số CCCD phải gồm đúng 12 chữ số.";

    public const string AnyIdNumberError = "Số giấy tờ phải gồm 9 hoặc 12 chữ số.";

    /// <summary>
    /// Loại giấy (v1.27): không gửi hoặc null = <c>CCCD</c> (client cũ); <c>CCCD</c>/<c>CMND</c> đúng chữ hoa; còn lại (kể cả chuỗi rỗng) null = lỗi.
    /// </summary>
    public static string? DocType(string? raw) =>
        raw is null ? Cccd : raw.Trim() is var t && t is Cccd or Cmnd ? t : null;

    /// <summary>Bỏ ký tự điều khiển, trim, chuẩn NFC. Null khi chuỗi không phải Unicode hợp lệ (nửa cặp surrogate): Normalize ném.</summary>
    public static string? Clean(string? raw)
    {
        var sb = new StringBuilder((raw ?? "").Length);
        foreach (var c in raw ?? "")
            if (char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
                sb.Append(c);
        try { return sb.ToString().Trim().Normalize(NormalizationForm.FormC); }
        catch (ArgumentException) { return null; }
    }

    public static string Date(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool TryDate(string raw, out DateOnly date) =>
        DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static PassDto Dto(Pass p) => new(p.Id, p.IdNumber, p.FullName, p.DateOfBirth is { } d ? Date(d) : null, p.Gender, p.Direction,
        p.Note, IsoTime.Utc(p.At.UtcDateTime), p.RecordedBy, p.EditReason, p.EditedBy, p.EditedAt is { } e ? IsoTime.Utc(e.UtcDateTime) : null, p.DocType);

    public static LastPassDto Last(Pass p) => new(p.Direction, IsoTime.Utc(p.At.UtcDateTime), p.FullName, p.DateOfBirth is { } d ? Date(d) : null, p.Gender, p.DocType);

    /// <summary>
    /// Khoảng ngày của tra cứu và thống kê: mặc định 30 ngày tới hôm nay, tối đa 366, năm 2000–2100 (tránh tràn khi đổi múi giờ).
    /// Ghi lỗi vào <paramref name="errors"/>; trả khoảng dùng được khi không có lỗi.
    /// </summary>
    public static (DateOnly From, DateOnly To) Range(string? from, string? to, TimeProvider time, IDictionary<string, string[]> errors)
    {
        DateOnly? Parse(string? raw, string field)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            if (TryDate(raw, out var d)) return d;
            errors[field] = ["Ngày phải có dạng yyyy-MM-dd."];
            return null;
        }
        var toDate = Parse(to, "to");
        var fromDate = Parse(from, "from");
        if (errors.ContainsKey("from") || errors.ContainsKey("to")) return default;
        var end = toDate ?? TodayInVietnam(time);
        var start = fromDate ?? DateOnly.FromDayNumber(Math.Max(0, end.DayNumber - (DefaultDays - 1)));
        if (start.Year < 2000 || end.Year > 2100) errors["from"] = ["Ngày phải nằm trong khoảng năm 2000–2100."];
        else if (start > end) errors["from"] = ["Ngày bắt đầu phải trước hoặc bằng ngày kết thúc."];
        else if (end.DayNumber - start.DayNumber + 1 > MaxDays) errors["to"] = [$"Khoảng ngày tối đa {MaxDays} ngày."];
        return (start, end);
    }

    /// <summary>Kiểm body POST; trả lượt sẵn sàng lưu (chưa có giờ, người ghi) hoặc null khi có lỗi.</summary>
    public static Pass? Validate(PassRequest? body, TimeProvider time, IDictionary<string, string[]> errors)
    {
        var docType = DocType(body?.DocType);
        if (docType is null) errors["docType"] = ["Loại giấy phải là 'CCCD' hoặc 'CMND'."];
        var idNumber = IdNumber(body?.IdNumber, docType);
        if (idNumber is null) errors["idNumber"] = [docType is null ? AnyIdNumberError : IdNumberError(docType)];

        var fullName = Clean(body?.FullName);
        if (string.IsNullOrEmpty(fullName) || fullName.Length > FullNameMaxLength)
            errors["fullName"] = [$"Họ tên phải từ 1 đến {FullNameMaxLength} ký tự."];

        DateOnly? dateOfBirth = null;
        if (!string.IsNullOrWhiteSpace(body?.DateOfBirth))
        {
            if (!TryDate(body.DateOfBirth, out var dob)) errors["dateOfBirth"] = ["Ngày sinh phải có dạng yyyy-MM-dd."];
            else if (dob > TodayInVietnam(time)) errors["dateOfBirth"] = ["Ngày sinh không được ở tương lai."];
            else if (dob.Year < 1900) errors["dateOfBirth"] = ["Ngày sinh phải từ năm 1900."];
            else dateOfBirth = dob;
        }

        string? gender = null;
        if (!string.IsNullOrWhiteSpace(body?.Gender))
        {
            gender = Clean(body.Gender);
            if (gender is not ("Nam" or "Nữ")) errors["gender"] = ["Giới tính phải là 'Nam' hoặc 'Nữ'."];
        }

        var direction = body?.Direction?.Trim();
        if (direction is not (In or Out)) errors["direction"] = ["Hướng phải là 'in' hoặc 'out'."];

        var note = Clean(body?.Note);
        if (body?.Note is not null && note is null) errors["note"] = ["Ghi chú có ký tự không hợp lệ."];
        else if (note?.Length > NoteMaxLength) errors["note"] = [$"Ghi chú tối đa {NoteMaxLength} ký tự."];

        return errors.Count > 0 ? null : new Pass
        {
            IdNumber = idNumber!,
            DocType = docType!,
            FullName = fullName!,
            DateOfBirth = dateOfBirth,
            Gender = gender,
            Direction = direction!,
            Note = string.IsNullOrEmpty(note) ? null : note,
        };
    }

    /// <summary>Kiểm body PUT (v1.24): luật như POST cộng <c>editReason</c> bắt buộc 1–500 ký tự. Trả (lượt mới, lý do) hoặc null.</summary>
    public static (Pass Pass, string Reason)? ValidateEdit(PassEditRequest? body, TimeProvider time, IDictionary<string, string[]> errors)
    {
        var pass = Validate(body is null ? null : new PassRequest(body.IdNumber, body.FullName, body.DateOfBirth, body.Gender, body.Direction, body.Note, body.DocType),
            time, errors);
        var reason = Clean(body?.EditReason);
        if (string.IsNullOrEmpty(reason) || reason.Length > EditReasonMaxLength)
            errors["editReason"] = [$"Lý do sửa phải từ 1 đến {EditReasonMaxLength} ký tự."];
        return errors.Count > 0 ? null : (pass!, reason!);
    }

    /// <summary>Các trường đổi, dạng "tên: cũ → mới", cho nhật ký gate.edit. Rỗng nếu không đổi gì.</summary>
    public static List<string> Changes(Pass before, Pass after)
    {
        var list = new List<string>();
        void Add(string name, string? a, string? b) { if (!string.Equals(a, b, StringComparison.Ordinal)) list.Add($"{name}: '{a}' → '{b}'"); }
        // Tên tiếng Việt theo contract v1.27 (các trường khác giữ tên JSON như trước, không đổi để nhật ký cũ vẫn đồng dạng).
        Add("loại giấy", before.DocType, after.DocType);
        Add("idNumber", before.IdNumber, after.IdNumber);
        Add("fullName", before.FullName, after.FullName);
        Add("dateOfBirth", before.DateOfBirth is { } d1 ? Date(d1) : null, after.DateOfBirth is { } d2 ? Date(d2) : null);
        Add("gender", before.Gender, after.Gender);
        Add("direction", before.Direction, after.Direction);
        Add("note", before.Note, after.Note);
        return list;
    }

    /// <summary>
    /// Thống kê (mục 22.4) trên các lượt trong khoảng. <paramref name="rows"/> đã sắp theo (At, Id).
    /// Thời gian ở lại: mỗi lượt "in" ghép với lượt kế tiếp cùng CCCD nếu lượt đó là "out"; "in" rồi "in" thì "in" đầu không có cặp.
    /// </summary>
    public static GateStatsDto Stats(DateOnly from, DateOnly to, IReadOnlyList<(string IdNumber, string Direction, DateTimeOffset At)> rows, int insideNow)
    {
        var stays = new List<double>();
        foreach (var person in rows.GroupBy(r => r.IdNumber, StringComparer.Ordinal))
        {
            var list = person.ToList();
            for (var i = 0; i + 1 < list.Count; i++)
                if (list[i].Direction == In && list[i + 1].Direction == Out)
                    stays.Add((list[i + 1].At - list[i].At).TotalMinutes);
        }
        var byDay = rows.GroupBy(r => DayInVietnam(r.At))
            .ToDictionary(g => g.Key, g => (In: g.Count(r => r.Direction == In), Out: g.Count(r => r.Direction == Out)));
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => from.AddDays(i))
            .Select(d => byDay.TryGetValue(d, out var c) ? new GateDayDto(Date(d), c.In, c.Out) : new GateDayDto(Date(d), 0, 0))
            .ToList();
        return new GateStatsDto(Date(from), Date(to),
            rows.Count(r => r.Direction == In), rows.Count(r => r.Direction == Out),
            rows.Select(r => r.IdNumber).Distinct(StringComparer.Ordinal).Count(), insideNow,
            stays.Count == 0 ? null : Math.Round(stays.Average(), 1, MidpointRounding.AwayFromZero), days);
    }
}

/// <summary>Truy vấn và ghi trên <see cref="GateDbContext"/>. Mỗi lời gọi mở 1 context ngắn hạn từ pool.</summary>
public sealed class GateStore(IDbContextFactory<GateDbContext> factory)
{
    public async Task<Pass> AddAsync(Pass pass, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.Passes.Add(pass);
        await db.SaveChangesAsync(ct);
        return pass;
    }

    /// <summary>
    /// Sửa lượt <paramref name="id"/> (v1.24): chép các trường dữ liệu từ <paramref name="edit"/>, giữ At/RecordedBy, ghi lý do/người/giờ sửa.
    /// Trả (bản trước khi sửa, bản sau) hoặc null nếu không có id. Hai người sửa cùng lúc: người lưu sau thắng (mỗi lần đều có dòng nhật ký).
    /// </summary>
    public async Task<(Pass Before, Pass After)?> UpdateAsync(long id, Pass edit, string reason, string editedBy, DateTimeOffset editedAt, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        if (await db.Passes.FirstOrDefaultAsync(p => p.Id == id, ct) is not { } pass) return null;
        var before = new Pass
        {
            Id = pass.Id, IdNumber = pass.IdNumber, DocType = pass.DocType, FullName = pass.FullName, DateOfBirth = pass.DateOfBirth, Gender = pass.Gender,
            Direction = pass.Direction, Note = pass.Note, At = pass.At, RecordedBy = pass.RecordedBy,
        };
        pass.IdNumber = edit.IdNumber;
        pass.DocType = edit.DocType;
        pass.FullName = edit.FullName;
        pass.DateOfBirth = edit.DateOfBirth;
        pass.Gender = edit.Gender;
        pass.Direction = edit.Direction;
        pass.Note = edit.Note;
        pass.EditReason = reason;
        pass.EditedBy = editedBy;
        pass.EditedAt = editedAt;
        // v1.25: lưu từng lần sửa, cùng SaveChanges (một giao dịch) với bản ghi lượt.
        var changes = GateRules.Changes(before, pass);
        // Giữ nguyên chữ Unicode (encoder mặc định đổi mỗi chữ có dấu thành \uXXXX, 6 ký tự, làm ghi chú 500 chữ vượt cột 4000).
        // Với encoder này: ghi chú ≤ 500 (cũ + mới), họ tên ≤ 100, các trường khác ngắn: dưới ~1.500 ký tự.
        db.PassEdits.Add(new PassEdit { PassId = id, Reason = reason, EditedBy = editedBy, EditedAt = editedAt, Changes = System.Text.Json.JsonSerializer.Serialize(changes, ChangesJson) });
        await db.SaveChangesAsync(ct);
        return (before, pass);
    }

    private static readonly System.Text.Json.JsonSerializerOptions ChangesJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>v1.25: các lần sửa của lượt <paramref name="id"/>, mới trước; null nếu không có lượt đó.</summary>
    public async Task<List<PassEditDto>?> EditsAsync(long id, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        if (!await db.Passes.AnyAsync(p => p.Id == id, ct)) return null;
        var rows = await db.PassEdits.Where(x => x.PassId == id).OrderByDescending(x => x.EditedAt).ThenByDescending(x => x.Id).ToListAsync(ct);
        return rows.Select(x => new PassEditDto(x.Reason, x.EditedBy, IsoTime.Utc(x.EditedAt.UtcDateTime),
            System.Text.Json.JsonSerializer.Deserialize<List<string>>(x.Changes) ?? [])).ToList();
    }

    public async Task<Pass?> LastAsync(string idNumber, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Passes.Where(p => p.IdNumber == idNumber)
            .OrderByDescending(p => p.At).ThenByDescending(p => p.Id).FirstOrDefaultAsync(ct);
    }

    public async Task<PageDto<PassDto>> PageAsync(string? idNumber, string? term, string? gender, string? direction, DateOnly from, DateOnly to, PageRequest paging, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var passes = InRange(db, from, to);
        if (idNumber is not null) passes = passes.Where(p => p.IdNumber == idNumber);
        if (gender is not null) passes = passes.Where(p => p.Gender == gender);
        if (direction is not null) passes = passes.Where(p => p.Direction == direction);
        if (term is not null)
            passes = term.All(char.IsAsciiDigit)
                ? passes.Where(p => p.IdNumber.Contains(term))
                // Không phân biệt hoa thường và dấu: "nghiem" tìm ra "Nghiệm".
                : passes.Where(p => EF.Functions.Collate(p.FullName, "Vietnamese_CI_AI").Contains(term));
        var total = await passes.CountAsync(ct);
        if (paging.IsBeyond(total)) return new PageDto<PassDto>([], total, paging.Page, paging.PageSize);
        var rows = await passes.OrderByDescending(p => p.At).ThenByDescending(p => p.Id)
            .Skip((int)paging.Skip).Take(paging.PageSize).ToListAsync(ct);
        return new PageDto<PassDto>(rows.Select(GateRules.Dto).ToList(), total, paging.Page, paging.PageSize);
    }

    public async Task<GateStatsDto> StatsAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await InRange(db, from, to).OrderBy(p => p.At).ThenBy(p => p.Id)
            .Select(p => new { p.IdNumber, p.Direction, p.At }).ToListAsync(ct);
        // Lượt mới nhất của mỗi CCCD (mọi thời điểm) là "in": không có lượt nào sau nó. Dùng chỉ mục (IdNumber, At).
        var insideNow = await db.Passes
            .Where(p => p.Direction == GateRules.In
                && !db.Passes.Any(q => q.IdNumber == p.IdNumber && (q.At > p.At || (q.At == p.At && q.Id > p.Id))))
            .Select(p => p.IdNumber).Distinct().CountAsync(ct);
        return GateRules.Stats(from, to, rows.Select(r => (r.IdNumber, r.Direction, r.At)).ToList(), insideNow);
    }

    private static IQueryable<Pass> InRange(GateDbContext db, DateOnly from, DateOnly to)
    {
        var start = GateRules.StartUtc(from);
        var end = GateRules.StartUtc(to.AddDays(1));
        return db.Passes.Where(p => p.At >= start && p.At < end);
    }
}
