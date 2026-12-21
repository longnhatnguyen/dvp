using System.Globalization;

using DvpDashboard.Api.Modules.Reporting.Public;
using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Reporting.Kpi;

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

/// <summary>
/// Kỳ báo cáo đã cắt theo phạm vi dữ liệu. Partial = kỳ lịch chưa kết thúc (lũy kế tới ngày có dữ liệu).
/// <see cref="Year"/>, <see cref="Index"/>: contract v1.7 mục 15.1 (tuần: năm ISO, số tuần ISO).
/// </summary>
public sealed record Period(PeriodType Type, int Year, int Index, DateRange Range, bool Partial)
{
    /// <summary>Độ dài tối đa của kỳ tuỳ chọn, tính cả hai đầu.</summary>
    public const int MaxCustomDays = ReportingLimits.MaxCustomDays;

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
