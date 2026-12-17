using System.Globalization;

namespace DvpDashboard.Api.Kpi;

/// <summary>Kiểu kỳ báo cáo (contract v1.7 mục 15.1). Tên viết thường là giá trị <c>periodType</c>.</summary>
public enum PeriodType { Month, Quarter, Year, Week, Day, Mtd, Qtd, Ytd, Custom }

/// <summary>
/// Cách gom số container/RoRo/chuyến của 1 khoảng (contract v1.7 mục 15.3).
/// Recording: theo kỳ ghi nhận (tháng) của chuyến — tháng, quý, năm, lũy kế.
/// WorkDate: theo ngày tác nghiệp (chuyến: theo ngày ATD) — ngày, tuần, tuỳ chọn. Khác Recording ở chuyến giáp tháng:
/// kỳ ghi nhận là theo tháng nên không chia được cho ngày hay tuần.
/// </summary>
public enum Basis { Recording, WorkDate }

/// <summary>1 khoảng ngày cùng cách gom số của nó. Mọi số theo khoảng của <see cref="PortMetrics"/> nhận kiểu này.</summary>
public readonly record struct Slice(DateRange Range, Basis Basis);

public readonly record struct DateRange(DateOnly Start, DateOnly End)
{
    public bool Contains(DateOnly d) => d >= Start && d <= End;

    public int Days => End.DayNumber - Start.DayNumber + 1;

    /// <summary>Ngày cuối là ngày cuối tháng: khoảng gồm trọn tháng cuối (nếu bắt đầu ngày 1).</summary>
    public bool EndsOnMonthEnd => End.Day == DateTime.DaysInMonth(End.Year, End.Month);

    /// <summary>
    /// Dời khoảng ngày sang năm khác. Ngày cuối tháng vẫn giữ là ngày cuối tháng:
    /// T2/2025 (01–28/02) lùi 1 năm phải ra 01–29/02/2024, không phải 01–28/02/2024.
    /// </summary>
    public DateRange ShiftYears(int years) => ShiftMonths(12 * years);

    /// <summary>
    /// Dời khoảng theo tháng, giữ ngày cuối tháng là ngày cuối tháng (01–31/03 lùi 1 tháng ra 01–28/02, không phải 01–03/03).
    /// Ngày không có ở tháng đích thì lấy ngày cuối tháng đó (30/03 lùi 1 tháng ra 28/02).
    /// </summary>
    public DateRange ShiftMonths(int months) => new(Start.AddMonths(months), ShiftKeepingMonthEnd(End, months));

    public DateRange ShiftDays(int days) => new(Start.AddDays(days), End.AddDays(days));

    /// <summary>
    /// Dời theo lịch, cùng số ngày ở cả hai đầu; ngày không có ở tháng đích thì lấy ngày cuối tháng đó (lũy kế tháng, quý, contract v1.8
    /// mục 15.2). Khác <see cref="ShiftMonths"/>: ngày cuối tháng KHÔNG được kéo theo cuối tháng đích, 01–30/04 lùi 1 tháng ra 01–30/03.
    /// </summary>
    public DateRange ShiftMonthsSameDay(int months) => new(Start.AddMonths(months), End.AddMonths(months));

    private static DateOnly ShiftKeepingMonthEnd(DateOnly date, int months)
    {
        var shifted = date.AddMonths(months);
        if (date.Day != DateTime.DaysInMonth(date.Year, date.Month)) return shifted;
        return new DateOnly(shifted.Year, shifted.Month, DateTime.DaysInMonth(shifted.Year, shifted.Month));
    }

    public static DateRange OfMonth(int year, int month)
    {
        var start = new DateOnly(year, month, 1);
        return new DateRange(start, start.AddMonths(1).AddDays(-1));
    }

    public IEnumerable<DateOnly> MonthStarts()
    {
        for (var m = new DateOnly(Start.Year, Start.Month, 1); m <= End; m = m.AddMonths(1))
            yield return m;
    }

    public IEnumerable<DateOnly> EachDay()
    {
        for (var d = Start; d <= End; d = d.AddDays(1))
            yield return d;
    }

    /// <summary>Khoảng viết gọn cho nhãn (contract v1.7 mục 15.2): "16/12/2026", "01–07/12/2026", "15/11–14/12/2026", "15/12/2025–14/01/2026".</summary>
    public string Text =>
        Start == End ? Dmy(Start)
        : Start.Year != End.Year ? $"{Dmy(Start)}–{Dmy(End)}"
        : Start.Month != End.Month ? $"{Fmt(Start, "dd/MM")}–{Dmy(End)}"
        : $"{Fmt(Start, "dd")}–{Dmy(End)}";

    private static string Dmy(DateOnly d) => Fmt(d, "dd/MM/yyyy");

    internal static string Fmt(DateOnly d, string format) => d.ToString(format, CultureInfo.InvariantCulture);
}

/// <summary>
/// Kỳ báo cáo đã cắt theo phạm vi dữ liệu. Partial = kỳ lịch chưa kết thúc (lũy kế tới ngày có dữ liệu).
/// <see cref="Year"/>, <see cref="Index"/>: contract v1.7 mục 15.1 (tuần: năm ISO, số tuần ISO).
/// </summary>
public sealed record Period(PeriodType Type, int Year, int Index, DateRange Range, bool Partial)
{
    /// <summary>Độ dài tối đa của kỳ tuỳ chọn, tính cả hai đầu.</summary>
    public const int MaxCustomDays = 366;

    public Basis Basis => Type is PeriodType.Day or PeriodType.Week or PeriodType.Custom ? Basis.WorkDate : Basis.Recording;

    public Slice Slice => new(Range, Basis);

    public string Label
    {
        get
        {
            var name = Type switch
            {
                PeriodType.Month => $"Tháng {Index}/{Year}",
                PeriodType.Quarter => $"Quý {Index}/{Year}",
                PeriodType.Year => $"Năm {Year}",
                PeriodType.Week => $"Tuần {Index}/{Year}",
                PeriodType.Day => $"Ngày {Range.Text}",
                PeriodType.Mtd => $"Lũy kế tháng {Index}/{Year} ({DayMonthText})",
                PeriodType.Qtd => $"Lũy kế quý {Index}/{Year} ({DayMonthText})",
                PeriodType.Ytd => $"Lũy kế năm {Range.Text}",
                _ => Range.Text,
            };
            if (Partial) return $"{name} (lũy kế đến {DateRange.Fmt(Range.End, "dd/MM")})";
            return Type == PeriodType.Week ? $"{name} ({Range.Text})" : name;
        }
    }

    /// <summary>Khoảng trong cùng năm, không ghi năm: "01–17/12", "01/10–17/12".</summary>
    private string DayMonthText => Range.Start.Month == Range.End.Month
        ? $"{DateRange.Fmt(Range.Start, "dd")}–{DateRange.Fmt(Range.End, "dd/MM")}"
        : $"{DateRange.Fmt(Range.Start, "dd/MM")}–{DateRange.Fmt(Range.End, "dd/MM")}";

    /// <summary>Thứ 2 của tuần ISO <paramref name="week"/> thuộc năm ISO <paramref name="isoYear"/>.</summary>
    public static DateOnly WeekStart(int isoYear, int week) =>
        DateOnly.FromDateTime(ISOWeek.ToDateTime(isoYear, week, DayOfWeek.Monday));

    public static int IsoYear(DateOnly d) => ISOWeek.GetYear(d.ToDateTime(TimeOnly.MinValue));

    public static int IsoWeek(DateOnly d) => ISOWeek.GetWeekOfYear(d.ToDateTime(TimeOnly.MinValue));

    /// <summary>Kỳ lịch (tháng, quý, năm, tuần), cắt vào [dataStart, dataEnd]; null nếu sai chỉ số hoặc không chạm khoảng dữ liệu.</summary>
    public static Period? Resolve(PeriodType type, int year, int index, DateOnly dataStart, DateOnly dataEnd)
    {
        // Loại năm ngoài dải dữ liệu trước khi dựng ngày. Trước đây year=9999 làm AddYears tràn và trả 500.
        // Tuần theo năm ISO: 01/01/2025 thuộc tuần 1/2025 nhưng 29/12/2025 cũng thuộc tuần 1/2026.
        var (minYear, maxYear) = type == PeriodType.Week ? (IsoYear(dataStart), IsoYear(dataEnd)) : (dataStart.Year, dataEnd.Year);
        if (year < minYear || year > maxYear) return null;
        DateOnly start, end;
        switch (type)
        {
            case PeriodType.Month when index is >= 1 and <= 12:
                start = new DateOnly(year, index, 1);
                end = start.AddMonths(1).AddDays(-1);
                break;
            case PeriodType.Quarter when index is >= 1 and <= 4:
                start = new DateOnly(year, (index - 1) * 3 + 1, 1);
                end = start.AddMonths(3).AddDays(-1);
                break;
            case PeriodType.Year:
                start = new DateOnly(year, 1, 1);
                end = start.AddYears(1).AddDays(-1);
                index = 1;
                break;
            case PeriodType.Week when index >= 1 && index <= ISOWeek.GetWeeksInYear(year):
                start = WeekStart(year, index);
                end = start.AddDays(6);
                break;
            default:
                return null;
        }
        if (start > dataEnd || end < dataStart) return null;

        var partial = end > dataEnd;
        var range = new DateRange(start < dataStart ? dataStart : start, partial ? dataEnd : end);
        return new Period(type, year, index, range, partial);
    }

    /// <summary>
    /// Kỳ 1 ngày, hoặc lũy kế từ đầu tháng / đầu quý / 01/01 tới <paramref name="date"/> (cắt đầu ở dataStart). Người gọi đã kiểm date trong
    /// khoảng dữ liệu. Index: ngày, ytd là số thứ tự ngày trong năm; mtd là tháng; qtd là quý (contract v1.8 mục 15.1).
    /// </summary>
    public static Period OfDate(PeriodType type, DateOnly date, DateOnly dataStart)
    {
        var quarter = (date.Month - 1) / 3 + 1;
        var (start, index) = type switch
        {
            PeriodType.Day => (date, date.DayOfYear),
            PeriodType.Mtd => (new DateOnly(date.Year, date.Month, 1), date.Month),
            PeriodType.Qtd => (new DateOnly(date.Year, (quarter - 1) * 3 + 1, 1), quarter),
            PeriodType.Ytd => (new DateOnly(date.Year, 1, 1), date.DayOfYear),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Kỳ không dựng từ 1 ngày."),
        };
        return new Period(type, date.Year, index, new DateRange(start < dataStart ? dataStart : start, date), Partial: false);
    }

    public static Period Custom(DateOnly from, DateOnly to) =>
        new(PeriodType.Custom, to.Year, 0, new DateRange(from, to), Partial: false);
}
