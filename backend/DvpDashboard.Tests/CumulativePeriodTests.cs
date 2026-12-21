using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Shared;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Lũy kế tháng (<c>mtd</c>) và lũy kế quý (<c>qtd</c>), contract v1.8 mục 15.1–15.5: như <c>ytd</c> (theo kỳ ghi nhận, dừng ở <c>date</c>,
/// trục 12 tháng) nhưng có so kỳ trước.
/// </summary>
public sealed class CumulativePeriodTests
{
    private static void Seed(TosSyncFactory factory) => factory.Tos
        .Move("2026-12-05", "DECA", "DS", "2", 10).Ship("DECA", atd: "2026-12-06 06:00")
        // Kỳ trước của mtd 01–17/12 là 01–17/11: chuyến ghi nhận 11 chỉ tính phần làm tới 17/11.
        .Move("2026-11-10", "NOVA", "DS", "2", 7).Move("2026-11-20", "NOVA", "DS", "2", 5).Ship("NOVA", atd: "2026-11-21 06:00")
        .Move("2026-10-15", "OCTA", "DS", "2", 3).Ship("OCTA", atd: "2026-10-16 06:00")
        // Kỳ trước của qtd 01/10–17/12 là 01/07–17/09.
        .Move("2026-07-10", "JULA", "DS", "2", 4).Ship("JULA", atd: "2026-07-11 06:00")
        .Move("2026-09-10", "SEPA", "DS", "2", 6).Move("2026-09-25", "SEPA", "DS", "2", 8).Ship("SEPA", atd: "2026-09-26 06:00")
        // Cùng kỳ năm trước: 20/12/2025 sau ngày 17 nên không vào.
        .Move("2025-12-05", "OLDA", "DS", "2", 9).Ship("OLDA", atd: "2025-12-06 06:00")
        .Move("2025-12-20", "OLDB", "DS", "2", 100).Ship("OLDB", atd: "2025-12-21 06:00");

    [Fact]
    public async Task Month_to_date_counts_recorded_ships_up_to_the_day_and_compares_with_the_same_days()
    {
        await using var factory = new TosSyncFactory();
        Seed(factory);
        var bgd = await SyncedViewerAsync(factory, ("2025-09-01", "2026-12-17"));

        var mtd = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=mtd&date=2026-12-17&compare=prev");
        var period = mtd["period"]!;
        Assert.Equal(("mtd", 2026, 12), ((string?)period["type"], (int)period["year"]!, (int)period["index"]!));
        Assert.Equal(("2026-12-01", "2026-12-17"), ((string?)period["start"], (string?)period["end"]));
        Assert.Equal("Lũy kế tháng 12/2026 (01–17/12)", (string?)period["label"]);
        Assert.Equal(("recording", false), ((string?)period["basis"], (bool)period["partial"]!));
        Assert.Equal(10, (double?)Json.Kpi(mtd, "teu")["value"]);
        Assert.Equal(("prev", "2026-11-01", "2026-11-17", "Kỳ trước 01–17/11/2026"),
            ((string?)mtd["compare"], (string?)mtd["compareStart"], (string?)mtd["compareEnd"], (string?)mtd["compareLabel"]));
        Assert.Equal(7, (double?)Json.Kpi(mtd, "teu")["previous"]);

        Assert.Equal("month", (string?)mtd["axis"]);
        var monthly = Report(mtd, "tp_monthly");
        Assert.Equal(12, Json.Strings(monthly["categories"]).Count);
        Assert.Equal([11], Ints(monthly["highlight"]));
        Assert.Equal(10, Series(monthly, "actual")[11]);

        var yoy = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=mtd&date=2026-12-17");
        Assert.Equal(("yoy", "2025-12-01", "2025-12-17", "Cùng kỳ 2025"),
            ((string?)yoy["compare"], (string?)yoy["compareStart"], (string?)yoy["compareEnd"], (string?)yoy["compareLabel"]));
        Assert.Equal(9, (double?)Json.Kpi(yoy, "teu")["previous"]);

        // Lũy kế tới ngày cuối đã đồng bộ = tháng đang chạy, cả số lẫn kỳ so sánh.
        var month = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2026&index=12&compare=prev");
        Assert.Equal(KpiNumbers(month), KpiNumbers(mtd));
        Assert.Equal((string?)month["compareEnd"], (string?)mtd["compareEnd"]);

        // Ngày giữa tháng đã qua: dừng ở ngày đó (20/11 của NOVA không vào lũy kế tới 15/11).
        var november = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=mtd&date=2026-11-15");
        Assert.Equal(("Lũy kế tháng 11/2026 (01–15/11)", 7.0), ((string?)november["period"]!["label"], (double)Json.Kpi(november, "teu")["value"]!));
    }

    [Fact]
    public async Task Quarter_to_date_counts_recorded_ships_up_to_the_day_and_compares_with_the_same_day_of_the_previous_quarter()
    {
        await using var factory = new TosSyncFactory();
        Seed(factory);
        var bgd = await SyncedViewerAsync(factory, ("2025-09-01", "2026-12-17"));

        var qtd = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=qtd&date=2026-12-17&compare=prev");
        var period = qtd["period"]!;
        Assert.Equal(("qtd", 2026, 4), ((string?)period["type"], (int)period["year"]!, (int)period["index"]!));
        Assert.Equal(("2026-10-01", "2026-12-17"), ((string?)period["start"], (string?)period["end"]));
        Assert.Equal("Lũy kế quý 4/2026 (01/10–17/12)", (string?)period["label"]);
        Assert.Equal(("recording", false), ((string?)period["basis"], (bool)period["partial"]!));
        Assert.Equal(3 + 7 + 5 + 10, (double?)Json.Kpi(qtd, "teu")["value"]);
        Assert.Equal(("2026-07-01", "2026-09-17", "Kỳ trước 01/07–17/09/2026"),
            ((string?)qtd["compareStart"], (string?)qtd["compareEnd"], (string?)qtd["compareLabel"]));
        Assert.Equal(4 + 6, (double?)Json.Kpi(qtd, "teu")["previous"]);
        Assert.Equal([9, 10, 11], Ints(Report(qtd, "tp_monthly")["highlight"]));

        var yoy = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=qtd&date=2026-12-17&compare=yoy");
        Assert.Equal(("2025-10-01", "2025-12-17", "Cùng kỳ 2025"),
            ((string?)yoy["compareStart"], (string?)yoy["compareEnd"], (string?)yoy["compareLabel"]));
        Assert.Equal(9, (double?)Json.Kpi(yoy, "teu")["previous"]);

        var quarter = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=quarter&year=2026&index=4&compare=prev");
        Assert.Equal(KpiNumbers(quarter), KpiNumbers(qtd));
        Assert.Equal((string?)quarter["compareEnd"], (string?)qtd["compareEnd"]);
    }

    [Theory]
    [InlineData("periodType=mtd&date=2099-01-01")]
    [InlineData("periodType=qtd&date=2024-11-30")]
    [InlineData("periodType=mtd&date=17-12-2026")]
    [InlineData("periodType=qtd&date=2026-02-30&compare=prev")]
    public async Task Cumulative_month_and_quarter_reject_a_date_outside_the_data(string query)
    {
        await using var factory = new DvpApiFactory();
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);

        using var response = await bgd.GetAsync($"/api/dashboard/throughput?{query}");

        var problem = await Expect.ValidationError(response, "date");
        Assert.Single(problem["errors"]!.AsObject());
    }

    [Fact]
    public async Task Meta_lists_cumulative_month_and_quarter_between_year_and_ytd()
    {
        await using var factory = new DvpApiFactory();
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);

        var meta = await bgd.GetObjectAsync("/api/meta");
        Assert.Equal(["day", "week", "month", "quarter", "year", "mtd", "qtd", "ytd", "custom"], Json.Strings(meta["periodTypes"]));
    }

    private static List<(string?, double?, double?)> KpiNumbers(JsonObject dashboard) =>
        Json.Objects(dashboard["kpis"]).Select(k => ((string?)k["code"], (double?)k["value"], (double?)k["previous"])).ToList();

    private static async Task<ApiSession> SyncedViewerAsync(TosSyncFactory factory, params (string From, string To)[] runs)
    {
        using (var admin = new ApiSession(factory))
        {
            await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
            foreach (var (from, to) in runs)
            {
                using var sync = await admin.PostAsync("/api/sync/tos", new { from, to });
                await Expect.Status(sync, HttpStatusCode.OK);
            }
        }
        var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        return bgd;
    }

    private static JsonObject Report(JsonObject dashboard, string id) =>
        Json.Objects(dashboard["reports"]).Single(r => (string?)r["id"] == id);

    private static List<int> Ints(JsonNode? array) => array!.AsArray().Select(v => (int)v!).ToList();

    private static List<double?> Series(JsonObject report, string role) =>
        Json.Objects(report["series"]).Single(s => (string?)s["role"] == role)["data"]!.AsArray().Select(v => (double?)v).ToList();
}

/// <summary>Kỳ so sánh thuần của lũy kế tháng, quý (contract v1.8 mục 15.2): tháng trước ngắn hơn, 29/02, cắt ở dataStart.</summary>
public sealed class CumulativeComparisonRuleTests
{
    private static readonly DateOnly DataStart = new(2024, 12, 1);

    [Fact]
    public void Month_to_date_previous_month_is_cut_at_its_end_and_yoy_moves_29_february_to_28()
    {
        var march31 = Period.OfDate(PeriodType.Mtd, new DateOnly(2028, 3, 31), DataStart);
        Assert.Equal(new DateRange(new(2028, 3, 1), new(2028, 3, 31)), march31.Range);
        Assert.Equal((2028, 3, false), (march31.Year, march31.Index, march31.Partial));
        Assert.Equal("Lũy kế tháng 3/2028 (01–31/03)", march31.Label);
        Assert.Equal(new DateRange(new(2028, 2, 1), new(2028, 2, 29)), Comparison.For(march31, CompareMode.Prev).Range);

        // "Từ ngày 01 tới cùng ngày": 30/04 so với 01–30/03 (không phải trọn tháng 3).
        var april30 = Period.OfDate(PeriodType.Mtd, new DateOnly(2027, 4, 30), DataStart);
        Assert.Equal(new DateRange(new(2027, 3, 1), new(2027, 3, 30)), Comparison.For(april30, CompareMode.Prev).Range);
        Assert.Equal("Kỳ trước 01–30/03/2027", Comparison.For(april30, CompareMode.Prev).Label);

        var leap = Period.OfDate(PeriodType.Mtd, new DateOnly(2028, 2, 29), DataStart);
        var yoy = Comparison.For(leap, CompareMode.Yoy);
        Assert.Equal(new DateRange(new(2027, 2, 1), new(2027, 2, 28)), yoy.Range);
        Assert.Equal("Cùng kỳ 2027", yoy.Label);

        // Tháng 1: kỳ trước nằm ở năm cũ, nhãn viết gọn vì cả khoảng trong 1 năm.
        var january = Period.OfDate(PeriodType.Mtd, new DateOnly(2027, 1, 17), DataStart);
        Assert.Equal("Kỳ trước 01–17/12/2026", Comparison.For(january, CompareMode.Prev).Label);
    }

    [Fact]
    public void Quarter_to_date_compares_the_same_day_of_the_previous_quarter()
    {
        var q1 = Period.OfDate(PeriodType.Qtd, new DateOnly(2027, 2, 17), DataStart);
        Assert.Equal(new DateRange(new(2027, 1, 1), new(2027, 2, 17)), q1.Range);
        Assert.Equal((2027, 1), (q1.Year, q1.Index));
        Assert.Equal("Lũy kế quý 1/2027 (01/01–17/02)", q1.Label);
        var prev = Comparison.For(q1, CompareMode.Prev);
        Assert.Equal(new DateRange(new(2026, 10, 1), new(2026, 11, 17)), prev.Range);
        Assert.Equal("Kỳ trước 01/10–17/11/2026", prev.Label);

        // Tháng 3 dài hơn tháng 12: 31/03 → 31/12; tháng 5 dài hơn tháng 2: 31/05 → 28/02.
        Assert.Equal(new DateOnly(2026, 12, 31), Comparison.For(Period.OfDate(PeriodType.Qtd, new DateOnly(2027, 3, 31), DataStart), CompareMode.Prev).Range.End);
        Assert.Equal(new DateOnly(2027, 2, 28), Comparison.For(Period.OfDate(PeriodType.Qtd, new DateOnly(2027, 5, 31), DataStart), CompareMode.Prev).Range.End);
        Assert.Equal(new DateRange(new(2026, 1, 1), new(2026, 2, 17)), Comparison.For(q1, CompareMode.Yoy).Range);
        Assert.True(Comparison.Supports(PeriodType.Mtd, CompareMode.Prev));
        Assert.True(Comparison.Supports(PeriodType.Qtd, CompareMode.Prev));
    }

    [Fact]
    public void Cumulative_periods_start_at_data_start_when_the_month_or_quarter_began_earlier()
    {
        var q4 = Period.OfDate(PeriodType.Qtd, new DateOnly(2024, 12, 10), DataStart);
        Assert.Equal(new DateRange(new(2024, 12, 1), new(2024, 12, 10)), q4.Range);
        Assert.Equal("Lũy kế quý 4/2024 (01–10/12)", q4.Label);
    }
}
