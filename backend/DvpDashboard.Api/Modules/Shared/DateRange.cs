using System.Globalization;

namespace DvpDashboard.Api.Modules.Shared;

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
