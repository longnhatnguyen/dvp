using DvpDashboard.Api.Data.Tos;

namespace DvpDashboard.Tests;

/// <summary>Định nghĩa số liệu TOS (contract mục 12.2, 12.3), kiểm thẳng trên <see cref="TosRules"/>.</summary>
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
}
