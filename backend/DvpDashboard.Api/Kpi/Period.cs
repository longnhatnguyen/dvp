namespace DvpDashboard.Api.Kpi;

public enum PeriodType { Month, Quarter, Year }

public readonly record struct DateRange(DateOnly Start, DateOnly End)
{
    public bool Contains(DateOnly d) => d >= Start && d <= End;

    public int Days => End.DayNumber - Start.DayNumber + 1;

    public DateRange ShiftYears(int years) => new(Start.AddYears(years), End.AddYears(years));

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
}

/// <summary>Kỳ báo cáo đã cắt theo phạm vi dữ liệu. Partial = kỳ chưa kết thúc (lũy kế tới ngày có dữ liệu).</summary>
public sealed record Period(PeriodType Type, int Year, int Index, DateRange Range, bool Partial)
{
    public string Label
    {
        get
        {
            var name = Type switch
            {
                PeriodType.Month => $"Tháng {Index}/{Year}",
                PeriodType.Quarter => $"Quý {Index}/{Year}",
                _ => $"Năm {Year}",
            };
            return Partial ? $"{name} (lũy kế đến {Range.End:dd/MM})" : name;
        }
    }

    public static Period? Resolve(PeriodType type, int year, int index, DateOnly dataStart, DateOnly dataEnd)
    {
        if (year < 1 || year > 9999) return null;
        DateOnly start;
        switch (type)
        {
            case PeriodType.Month when index is >= 1 and <= 12:
                start = new DateOnly(year, index, 1);
                break;
            case PeriodType.Quarter when index is >= 1 and <= 4:
                start = new DateOnly(year, (index - 1) * 3 + 1, 1);
                break;
            case PeriodType.Year:
                start = new DateOnly(year, 1, 1);
                index = 1;
                break;
            default:
                return null;
        }

        var end = type switch
        {
            PeriodType.Month => start.AddMonths(1).AddDays(-1),
            PeriodType.Quarter => start.AddMonths(3).AddDays(-1),
            _ => start.AddYears(1).AddDays(-1),
        };
        if (start > dataEnd || end < dataStart) return null;

        var partial = end > dataEnd;
        var range = new DateRange(start < dataStart ? dataStart : start, partial ? dataEnd : end);
        return new Period(type, year, index, range, partial);
    }
}
