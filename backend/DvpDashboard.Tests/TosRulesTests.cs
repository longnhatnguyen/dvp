using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Tests;

/// <summary>Định nghĩa số liệu TOS (contract v1.6 mục 8, 12.2, 12.3), kiểm thẳng trên <see cref="TosRules"/>.</summary>
public sealed class TosRulesTests
{
    [Theory]
    [InlineData(1.5, 1.5)]
    [InlineData(72, 72)]          // máy nặng ghi theo tấn: dưới ngưỡng, giữ nguyên
    [InlineData(100, 100)]        // đúng ngưỡng vẫn là tấn
    [InlineData(100.5, 0.1005)]   // trên ngưỡng: kg
    [InlineData(2796, 2.796)]     // xe con ghi theo kg (thấy ở TOS thật)
    [InlineData(8900, 8.9)]       // xe buýt ghi theo kg (thấy ở TOS thật)
    [InlineData(0, 0)]
    [InlineData(-3, 0)]
    public void Roro_weight_above_100_is_read_as_kilograms(double weight, double tonnes) =>
        Assert.Equal((decimal)tonnes, TosRules.RoroTonnes((decimal)weight));

    [Fact]
    public void Roro_missing_weight_counts_as_zero() => Assert.Equal(0m, TosRules.RoroTonnes(null));

    [Fact]
    public void Roro_tonnes_from_split_sums_equal_per_row_conversion()
    {
        // TOS cộng sẵn 2 phần theo ngưỡng; kết quả phải trùng cộng từng dòng.
        decimal?[] weights = [1.2m, 2.0m, null, 100m, 100.01m, 2796m, 8900m, -1m];
        var perRow = weights.Sum(w => TosRules.RoroTonnes(w));
        var tonnesPart = weights.Where(w => w > 0 && w <= TosRules.RoroKgThreshold).Sum(w => w!.Value);
        var kgPart = weights.Where(w => w > TosRules.RoroKgThreshold).Sum(w => w!.Value);
        Assert.Equal(perRow, TosRules.RoroTonnes(tonnesPart, kgPart));
    }

    [Theory]
    [InlineData("2", 1)]
    [InlineData("4", 2)]
    [InlineData("L", 2)]
    [InlineData("9", 1)]
    [InlineData("", 1)]
    public void Teu_follows_the_iso_size_code(string size, int teu) => Assert.Equal(teu, TosRules.TeuPerBox(size));

    [Theory]
    [InlineData("DS", true)]
    [InlineData("LD", true)]
    [InlineData("SD", false)]
    [InlineData("SL", false)]
    [InlineData("SS", false)]
    public void Only_discharge_and_load_count_as_throughput(string jobType, bool counts) =>
        Assert.Equal(counts, TosRules.IsThroughput(jobType));

    [Fact]
    public void Default_period_is_departure_month_then_last_work_month()
    {
        var fallback = new DateOnly(2026, 9, 15);
        Assert.Equal(new DateOnly(2026, 12, 1), TosRules.DefaultPeriod(new DateTime(2026, 12, 1, 2, 0, 0), new DateTime(2026, 11, 30, 23, 0, 0), fallback));
        Assert.Equal(new DateOnly(2026, 11, 1), TosRules.DefaultPeriod(null, new DateTime(2026, 11, 30, 23, 0, 0), fallback));
        Assert.Equal(new DateOnly(2026, 9, 1), TosRules.DefaultPeriod(null, null, fallback));
    }

    [Fact]
    public void Groups_differing_only_by_case_or_trailing_space_are_merged()
    {
        var day = new DateOnly(2026, 11, 1);
        var rows = TosSynchronizer.MergeContainers(
        [
            new TosContainerGroup(day, "ship1", "msc", "DS", "1", "F", "4", 3),
            new TosContainerGroup(day, "SHIP1 ", "MSC", "DS", "1", "F", "4", 2),
            new TosContainerGroup(day, "SHIP1", "MSC", "DS", "1", "F", "2", 4),
        ]);
        Assert.Equal(2, rows.Count);
        var forty = rows.Single(r => r.Size == "4");
        Assert.Equal(("SHIP1", "MSC", 5, 10), (forty.ShipKey, forty.Operator, forty.Boxes, forty.Teu));
        Assert.Equal(4, rows.Single(r => r.Size == "2").Teu);
    }

    // ---- contract v1.6 ----

    [Theory]
    [InlineData("2026-11-01", "2026-10-01")]
    [InlineData("2026-11-17", "2026-10-01")]
    [InlineData("2026-01-31", "2025-12-01")]
    public void Coverage_starts_at_the_first_day_of_the_previous_month(string start, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), TosRules.CoverageStart(DateOnly.Parse(start)));

    [Theory]
    [InlineData("2024-12-01", "2025-01-01")] // đồng bộ từ ngày 1: tháng sau đã đủ tháng liền trước
    [InlineData("2024-12-02", "2025-02-01")] // thiếu ngày 1 của tháng 12: tháng 1 chưa đủ
    [InlineData("2025-12-31", "2026-02-01")]
    public void First_reportable_month_has_its_previous_month_fully_synced(string earliestSynced, string expected)
    {
        var month = TosRules.FirstReportableMonth(DateOnly.Parse(earliestSynced));
        Assert.Equal(DateOnly.Parse(expected), month);
        Assert.True(TosRules.CoverageStart(month) >= DateOnly.Parse(earliestSynced));
        Assert.True(TosRules.CoverageStart(month.AddMonths(-1)) < DateOnly.Parse(earliestSynced)); // không muộn hơn cần thiết
    }

    [Fact]
    public void First_sync_starts_one_month_before_the_first_reportable_month() =>
        Assert.Equal(new DateOnly(2025, 1, 1), TosRules.FirstReportableMonth(TosRules.FirstSyncFrom));

    [Theory]
    [InlineData("2026-11-10 00:00", "2026-11-10 20:00", 20.0)]
    [InlineData("2026-11-01 00:00", "2026-11-08 00:00", 168.0)]  // đúng ngưỡng vẫn hợp lệ
    [InlineData("2026-11-01 00:00", "2026-11-08 00:01", null)]   // quá 168 giờ: sà lan gộp tháng, ATD gõ nhầm
    [InlineData("2026-11-10 00:00", "2026-11-10 00:00", null)]   // 0 giờ
    [InlineData("2026-11-10 00:00", "2026-11-09 23:00", null)]   // rời trước khi cập
    [InlineData(null, "2026-11-10 20:00", null)]
    [InlineData("2026-11-10 00:00", null, null)]
    public void Berth_hours_are_valid_only_between_zero_and_168(string? berthed, string? atd, double? hours) =>
        Assert.Equal(hours, TosRules.BerthHours(Time(berthed), Time(atd)));

    [Fact]
    public void Wait_hours_need_a_valid_call_and_arrival_before_berthing()
    {
        Assert.Equal(4, TosRules.WaitHours(Time("2026-11-09 20:00"), Time("2026-11-10 00:00"), Time("2026-11-10 20:00")));
        Assert.Equal(0, TosRules.WaitHours(Time("2026-11-10 00:00"), Time("2026-11-10 00:00"), Time("2026-11-10 20:00")));
        Assert.Null(TosRules.WaitHours(Time("2026-11-10 01:00"), Time("2026-11-10 00:00"), Time("2026-11-10 20:00")));
        Assert.Null(TosRules.WaitHours(null, Time("2026-11-10 00:00"), Time("2026-11-10 20:00")));
        Assert.Null(TosRules.WaitHours(Time("2026-11-01 00:00"), Time("2026-11-10 00:00"), Time("2026-11-20 00:00"))); // chuyến không hợp lệ
    }

    [Fact]
    public void Coverage_needs_a_continuous_union_of_runs()
    {
        var nov = new DateRange(new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 30));
        SyncCoverage Of(params (string From, string To)[] runs) =>
            new(runs.Select(r => new DateRange(DateOnly.Parse(r.From), DateOnly.Parse(r.To))).ToList(), null);

        Assert.True(Of(("2026-10-01", "2026-11-30")).Covers(nov));
        Assert.True(Of(("2026-11-15", "2026-11-30"), ("2026-10-01", "2026-11-14")).Covers(nov)); // liền nhau, không theo thứ tự
        Assert.True(Of(("2026-09-01", "2026-11-20"), ("2026-11-01", "2026-12-31")).Covers(nov)); // chồng nhau
        Assert.False(Of(("2026-10-01", "2026-11-13"), ("2026-11-15", "2026-11-30")).Covers(nov)); // khe đúng 1 ngày
        Assert.False(Of(("2026-10-02", "2026-11-30")).Covers(nov)); // thiếu ngày đầu
        Assert.False(Of(("2026-10-01", "2026-11-29")).Covers(nov)); // thiếu ngày cuối
        Assert.False(Of().Covers(nov));
    }

    private static DateTime? Time(string? value) =>
        value is null ? null : DateTime.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
