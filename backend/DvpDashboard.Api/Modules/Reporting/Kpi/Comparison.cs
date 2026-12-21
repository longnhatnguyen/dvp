using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Reporting.Kpi;

/// <summary>Chế độ so sánh (contract v1.7 mục 15.2). <c>plan</c> chưa có nguồn nên xử lý như Yoy.</summary>
public enum CompareMode { Yoy, Prev }

/// <summary>
/// Kỳ so sánh của 1 kỳ báo cáo: khoảng ngày, nhãn, và phép dời áp cho mọi khoảng con (ô biểu đồ theo ngày của tuần, tuỳ chọn),
/// để ô thứ i của kỳ so với đúng ô thứ i của kỳ so sánh.
/// </summary>
public sealed record Comparison(CompareMode Mode, DateRange Range, string Label, Func<DateRange, DateRange> Shift)
{
    public string Code => Mode == CompareMode.Prev ? "prev" : "yoy";

    /// <summary>
    /// Lũy kế năm không có "kỳ trước": 01/01–15/12 trước nó là gì thì không rõ; chỉ so cùng kỳ năm trước. Khác lũy kế tháng, quý
    /// (contract v1.8): có kỳ trước là tháng, quý liền trước tới cùng ngày.
    /// </summary>
    public static bool Supports(PeriodType type, CompareMode mode) => !(type == PeriodType.Ytd && mode == CompareMode.Prev);

    public static Comparison For(Period period, CompareMode mode)
    {
        if (!Supports(period.Type, mode))
            throw new InvalidOperationException($"Kỳ {period.Type} không có so sánh {mode}: phải bị chặn ở bước kiểm tham số.");

        Func<DateRange, DateRange> shift = (mode, period.Type) switch
        {
            // Tuần: cùng số tuần của năm ISO trước, cùng thứ. Năm trước không có tuần 53 thì tuần 52.
            (CompareMode.Yoy, PeriodType.Week) => WeekShift(period),
            // Lũy kế tháng, quý: lùi theo lịch, cùng ngày (29/02 → 28/02), không giữ ngày cuối tháng như kỳ tháng (contract v1.8 mục 15.2).
            (CompareMode.Yoy, PeriodType.Mtd or PeriodType.Qtd) => r => r.ShiftMonthsSameDay(-12),
            (CompareMode.Yoy, _) => r => r.ShiftYears(-1),
            (CompareMode.Prev, PeriodType.Mtd) => r => r.ShiftMonthsSameDay(-1),
            (CompareMode.Prev, PeriodType.Qtd) => r => r.ShiftMonthsSameDay(-3),
            (CompareMode.Prev, PeriodType.Month) => r => r.ShiftMonths(-1),
            (CompareMode.Prev, PeriodType.Quarter) => r => r.ShiftMonths(-3),
            (CompareMode.Prev, PeriodType.Year) => r => r.ShiftMonths(-12),
            (CompareMode.Prev, PeriodType.Week) => r => r.ShiftDays(-7),
            (CompareMode.Prev, PeriodType.Day) => r => r.ShiftDays(-1),
            // Tuỳ chọn: khoảng cùng số ngày ngay trước ngày đầu.
            _ => ShiftDaysOf(period.Range.Days),
        };
        var range = shift(period.Range);
        var label = mode switch
        {
            CompareMode.Prev => $"Kỳ trước {range.Text}",
            _ => period.Type switch
            {
                PeriodType.Month or PeriodType.Quarter or PeriodType.Year or PeriodType.Mtd or PeriodType.Qtd or PeriodType.Ytd => $"Cùng kỳ {range.Start.Year}",
                PeriodType.Week => $"Cùng kỳ tuần {PreviousYearWeek(period)}/{period.Year - 1}",
                _ => $"Cùng kỳ {range.Text}",
            },
        };
        return new Comparison(mode, range, label, shift);
    }

    private static Func<DateRange, DateRange> ShiftDaysOf(int days) => r => r.ShiftDays(-days);

    private static int PreviousYearWeek(Period week) =>
        Math.Min(week.Index, System.Globalization.ISOWeek.GetWeeksInYear(week.Year - 1));

    private static Func<DateRange, DateRange> WeekShift(Period week)
    {
        var offset = Period.WeekStart(week.Year - 1, PreviousYearWeek(week)).DayNumber - Period.WeekStart(week.Year, week.Index).DayNumber;
        return r => r.ShiftDays(offset);
    }
}
