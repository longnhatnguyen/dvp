using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Shared;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Kỳ ngày, tuần, lũy kế, tuỳ chọn và so kỳ trước (contract v1.7 mục 15). Số theo ngày tác nghiệp (ngày, tuần, tuỳ chọn) hay kỳ ghi
/// nhận (tháng, lũy kế), độ phủ, và kỳ so sánh cùng độ dài.
/// </summary>
public sealed class PeriodTypeTests
{
    /// <summary>
    /// Tuần ISO 1/2026 là 29/12/2025–04/01/2026: tính cả 2 ngày năm cũ, không tính 28/12 (tuần 52/2025) và 05/01 (tuần 2).
    /// Kỳ tuần gom theo ngày tác nghiệp: chuyến rời cầu tháng 1 (kỳ ghi nhận 01/2026) vẫn chia sản lượng theo ngày làm hàng.
    /// </summary>
    [Fact]
    public async Task Iso_week_crossing_the_new_year_counts_by_work_date()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2025-12-28", "WEEKA", "DS", "2", 1)
            .Move("2025-12-29", "WEEKA", "DS", "2", 10)
            .Ship("WEEKA", atd: "2026-01-02 06:00")
            .Move("2026-01-04", "WEEKB", "LD", "4", 3)
            .Move("2026-01-05", "WEEKB", "LD", "4", 100)
            .Ship("WEEKB", atd: "2026-01-06 06:00");
        var bgd = await SyncedViewerAsync(factory, ("2025-11-01", "2026-01-31"));

        var week = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=week&year=2026&index=1");
        var period = week["period"]!;
        Assert.Equal(("week", 2026, 1), ((string?)period["type"], (int)period["year"]!, (int)period["index"]!));
        Assert.Equal(("2025-12-29", "2026-01-04"), ((string?)period["start"], (string?)period["end"]));
        Assert.Equal("Tuần 1/2026 (29/12/2025–04/01/2026)", (string?)period["label"]);
        Assert.Equal("workDate", (string?)period["basis"]);
        Assert.Equal(10 + 6, (double?)Json.Kpi(week, "teu")["value"]);
        Assert.Equal(2, (double?)Json.Kpi(week, "vessel_calls")["value"]);

        // Trục theo ngày của tuần; đường so sánh là tuần 1 của năm ISO trước (30/12/2024–05/01/2025).
        Assert.Equal("day", (string?)week["axis"]);
        var monthly = Report(week, "tp_monthly");
        Assert.Equal(["29/12", "30/12", "31/12", "01/01", "02/01", "03/01", "04/01"], Json.Strings(monthly["categories"]));
        Assert.Equal(new double?[] { 10, 0, 0, 0, 0, 0, 6 }, Series(monthly, "actual"));
        Assert.Equal(("2024-12-30", "2025-01-05"), ((string?)week["compareStart"], (string?)week["compareEnd"]));
        Assert.Equal("Cùng kỳ tuần 1/2025", (string?)week["compareLabel"]);

        // Cùng chuyến xem theo tháng (kỳ ghi nhận): cả 2 chuyến rời cầu tháng 1 nên mọi ngày làm hàng thuộc tháng 1.
        var january = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2026&index=1");
        Assert.Equal(1 + 10 + 6 + 200, (double?)Json.Kpi(january, "teu")["value"]);
        Assert.Equal("recording", (string?)january["period"]!["basis"]);
    }

    /// <summary>
    /// So kỳ trước của tháng đang lũy kế: cùng số ngày đầu tháng trước (01–17/02), và chỉ tính tác nghiệp tới 17/02 dù chuyến
    /// ghi nhận tháng 2. Trước v1.7 kỳ so sánh lấy trọn tháng chuyến, nên so 17 ngày với cả tháng.
    /// </summary>
    [Fact]
    public async Task Previous_period_of_a_running_month_has_the_same_days_and_stops_at_its_last_day()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-02-10", "FEBA", "DS", "2", 7)
            .Ship("FEBA", atd: "2026-02-11 06:00")
            .Move("2026-02-17", "FEBB", "DS", "2", 4)
            .Move("2026-02-20", "FEBB", "DS", "2", 9)
            .Ship("FEBB", atd: "2026-02-21 06:00")
            .Move("2026-03-05", "MARA", "LD", "2", 2)
            .Ship("MARA", atd: "2026-03-06 06:00");
        var bgd = await SyncedViewerAsync(factory, ("2026-01-01", "2026-03-17"));

        var march = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2026&index=3&compare=prev");
        Assert.Equal("prev", (string?)march["compare"]);
        Assert.Equal(("2026-02-01", "2026-02-17"), ((string?)march["compareStart"], (string?)march["compareEnd"]));
        Assert.Equal("Kỳ trước 01–17/02/2026", (string?)march["compareLabel"]);
        Assert.Equal(2, (double?)Json.Kpi(march, "teu")["value"]);
        Assert.Equal(7 + 4, (double?)Json.Kpi(march, "teu")["previous"]);
        Assert.Equal(2, (double?)Json.Kpi(march, "vessel_calls")["previous"]);

        // Trọn tháng 2 vẫn tính cả ngày 20/02 của chuyến FEBB.
        var february = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2026&index=2&compare=prev");
        Assert.Equal(20, (double?)Json.Kpi(february, "teu")["value"]);
        Assert.Equal(("2026-01-01", "2026-01-31"), ((string?)february["compareStart"], (string?)february["compareEnd"]));

        // Ngày và tuỳ chọn: kỳ trước liền kề, cùng độ dài.
        var day = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=day&date=2026-02-20&compare=prev");
        Assert.Equal(("Ngày 20/02/2026", 9.0), ((string?)day["period"]!["label"], (double)Json.Kpi(day, "teu")["value"]!));
        Assert.Equal(("2026-02-19", "Kỳ trước 19/02/2026"), ((string?)day["compareEnd"], (string?)day["compareLabel"]));
        Assert.Equal(0, (double?)Json.Kpi(day, "teu")["previous"]);

        var custom = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=custom&from=2026-03-01&to=2026-03-10&compare=prev");
        Assert.Equal(("2026-02-19", "2026-02-28"), ((string?)custom["compareStart"], (string?)custom["compareEnd"]));
        Assert.Equal("Kỳ trước 19–28/02/2026", (string?)custom["compareLabel"]);
        Assert.Equal(2, (double?)Json.Kpi(custom, "teu")["value"]);
        Assert.Equal(9, (double?)Json.Kpi(custom, "teu")["previous"]); // theo ngày tác nghiệp: chỉ 20/02
    }

    /// <summary>
    /// Hồi quy (CR7, 17/12/2026: Sản lượng 12/2026 ra −37,2% vì so 01–17/12/2026 với trọn 12/2025): so cùng kỳ của tháng đang lũy kế
    /// chỉ lấy cùng số ngày năm trước, cả ở ô KPI lẫn cột tháng hiện tại của biểu đồ. Chuyến B ghi nhận 3/2025 nhưng làm hàng 25/03,
    /// sau ngày 17 nên không vào cùng kỳ. Các tháng đã qua vẫn so trọn tháng.
    /// </summary>
    [Fact]
    public async Task Same_period_last_year_of_a_running_month_stops_at_the_same_day()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2025-03-10", "OLDA", "DS", "2", 5)
            .Ship("OLDA", atd: "2025-03-11 06:00")
            .Move("2025-03-25", "OLDB", "DS", "2", 7)
            .Ship("OLDB", atd: "2025-03-26 06:00")
            .Move("2025-02-10", "OLDC", "DS", "2", 3)
            .Ship("OLDC", atd: "2025-02-11 06:00")
            .Move("2026-03-05", "NEWA", "LD", "2", 2)
            .Ship("NEWA", atd: "2026-03-06 06:00");
        var bgd = await SyncedViewerAsync(factory, ("2024-12-01", "2026-03-17"));

        foreach (var query in new[] { "periodType=month&year=2026&index=3", "periodType=quarter&year=2026&index=1", "periodType=year&year=2026" })
        {
            var march = await bgd.GetObjectAsync($"/api/dashboard/throughput?{query}&compare=yoy");
            Assert.Equal("2025-03-17", (string?)march["compareEnd"]);
            var expected = query.Contains("month", StringComparison.Ordinal) ? 5 : 5 + 3;
            Assert.Equal(expected, (double?)Json.Kpi(march, "teu")["previous"]);
            var compare = Series(Report(march, "tp_monthly"), "compare");
            Assert.Equal(new double?[] { 0, 3, 5 }, compare.Take(3));
            Assert.Equal(2, Series(Report(march, "tp_monthly"), "actual")[2]);
        }
    }

    /// <summary>
    /// Lũy kế 01/01 → 15/02/2026: theo kỳ ghi nhận, dừng ở 15/02. Chuyến ghi nhận 12/2025 không vào dù làm hàng 01/01; chuyến ghi nhận
    /// tháng 2 chỉ tính phần làm trước 16/02. So cùng kỳ 01/01–15/02/2025. Lũy kế không có so kỳ trước.
    /// </summary>
    [Fact]
    public async Task Year_to_date_counts_recorded_ships_up_to_the_chosen_day()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-01-01", "DECA", "DS", "2", 50)
            .Ship("DECA", atd: "2025-12-31 23:00")
            .Move("2026-01-09", "JANA", "DS", "2", 10)
            .Ship("JANA", atd: "2026-01-10 06:00")
            .Move("2026-02-14", "FEBC", "DS", "2", 3)
            .Move("2026-02-18", "FEBC", "DS", "2", 4)
            .Ship("FEBC", atd: "2026-02-20 06:00")
            .Move("2025-02-01", "OLDA", "DS", "2", 8)
            .Ship("OLDA", atd: "2025-02-02 06:00");
        var bgd = await SyncedViewerAsync(factory, ("2024-12-01", "2026-03-17"));

        var ytd = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=ytd&date=2026-02-15");
        Assert.Equal(("ytd", "2026-01-01", "2026-02-15"),
            ((string?)ytd["period"]!["type"], (string?)ytd["period"]!["start"], (string?)ytd["period"]!["end"]));
        Assert.Equal("Lũy kế năm 01/01–15/02/2026", (string?)ytd["period"]!["label"]);
        Assert.Equal(10 + 3, (double?)Json.Kpi(ytd, "teu")["value"]);
        Assert.Equal(("2025-01-01", "2025-02-15", "Cùng kỳ 2025"),
            ((string?)ytd["compareStart"], (string?)ytd["compareEnd"], (string?)ytd["compareLabel"]));
        Assert.Equal(8, (double?)Json.Kpi(ytd, "teu")["previous"]);
        Assert.Equal("month", (string?)ytd["axis"]);

        using var prev = await bgd.GetAsync("/api/dashboard/throughput?periodType=ytd&date=2026-02-15&compare=prev");
        await Expect.ValidationError(prev, "compare");
    }

    /// <summary>Độ phủ áp cho mọi kiểu kỳ: thiếu đúng 1 ngày đồng bộ (11/02) thì ngày, tuần, tuỳ chọn chạm nó là null, không phải 0.</summary>
    [Fact]
    public async Task One_missing_synced_day_leaves_short_periods_without_numbers()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2026-01-14", "GAPA", "DS", "2", 5)
            .Ship("GAPA", atd: "2026-01-15 06:00")
            .Move("2026-02-10", "GAPB", "DS", "2", 6)
            .Ship("GAPB", atd: "2026-02-10 20:00");
        var bgd = await SyncedViewerAsync(factory, ("2025-12-01", "2026-02-10"), ("2026-02-12", "2026-04-17"));

        async Task<double?> TeuAsync(string query) =>
            (double?)Json.Kpi(await bgd.GetObjectAsync($"/api/dashboard/throughput?{query}"), "teu")["value"];

        Assert.Equal(5, await TeuAsync("periodType=week&year=2026&index=3")); // 12–18/01, phủ từ 01/12/2025
        Assert.Equal(6, await TeuAsync("periodType=day&date=2026-02-10"));
        Assert.Equal(11, await TeuAsync("periodType=custom&from=2026-01-01&to=2026-02-10"));
        Assert.Null(await TeuAsync("periodType=day&date=2026-02-11"));
        Assert.Null(await TeuAsync("periodType=week&year=2026&index=7")); // 09–15/02
        Assert.Null(await TeuAsync("periodType=custom&from=2026-01-01&to=2026-02-11"));

        // Kỳ so sánh cũng theo độ phủ: 01/04 cần phủ từ 01/03 (đủ), kỳ trước 31/03 cần phủ từ 01/02 (thiếu 11/02).
        var april = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=day&date=2026-04-01&compare=prev");
        Assert.Equal(0, (double?)Json.Kpi(april, "teu")["value"]);
        Assert.Null((double?)Json.Kpi(april, "teu")["previous"]);
    }

    /// <summary>Màn RoRo theo tuần: gom theo ngày tác nghiệp, lượt tàu là chuyến có tác nghiệp trong tuần.</summary>
    [Fact]
    public async Task Roro_week_counts_units_tonnes_and_calls_by_work_date()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Roro.Add(new("2026-03-02".Day(), "RRAA", "MOL", "DS", "1", 40, 60m, 0m));
        factory.Tos.Roro.Add(new("2026-03-08".Day(), "RRBB", "MOL", "LD", "3", 10, 0m, 15000m));
        factory.Tos.Roro.Add(new("2026-03-09".Day(), "RRBB", "MOL", "LD", "3", 99, 0m, 0m)); // tuần sau
        factory.Tos.Roro.Add(new("2026-03-03".Day(), "", "", "DS", "", 2, 0m, 0m)); // không nối được chi tiết hàng
        factory.Tos.Ship("RRAA", atd: "2026-03-03 06:00").Ship("RRBB", atd: "2026-03-10 06:00");
        var bgd = await SyncedViewerAsync(factory, ("2026-02-01", "2026-03-17"));

        var roro = await bgd.GetObjectAsync("/api/dashboard/roro?periodType=week&year=2026&index=10"); // 02–08/03
        Assert.Equal(["roro_units", "roro_tonnes", "roro_calls", "roro_units_per_call"], Json.KpiCodes(roro));
        Assert.Equal(52, (double?)Json.Kpi(roro, "roro_units")["value"]);
        Assert.Equal(75, (double?)Json.Kpi(roro, "roro_tonnes")["value"]);
        Assert.Equal(2, (double?)Json.Kpi(roro, "roro_calls")["value"]);
        Assert.Equal(26, (double?)Json.Kpi(roro, "roro_units_per_call")["value"]);
        Assert.Equal(["rr_units", "rr_tonnes", "rr_calls", "rr_mix", "rr_operators"], Json.ReportIds(roro));
        Assert.Equal(["MOL", "Không xác định"], Json.Strings(Report(roro, "rr_operators")["categories"]));
    }

    [Theory]
    [InlineData("periodType=custom&from=2025-01-01&to=2026-01-02", "to")]   // 367 ngày
    [InlineData("periodType=custom&to=2025-03-01", "from")]
    [InlineData("periodType=custom&from=2025-03-02&to=2025-03-01", "to")]
    [InlineData("periodType=custom&from=2024-12-31&to=2025-03-01", "from")] // trước dataStart
    [InlineData("periodType=custom&from=2025-03-01&to=2099-01-01", "to")]   // sau dataEnd
    [InlineData("periodType=day&date=2024-12-31", "date")]
    [InlineData("periodType=day&date=2026-13-01", "date")]
    [InlineData("periodType=ytd&date=2099-01-01", "date")]
    [InlineData("periodType=week&year=2026&index=54", "index")]
    [InlineData("periodType=week&year=2030&index=1", "year")]
    [InlineData("periodType=shift&compare=prev", "periodType")]
    public async Task Invalid_new_period_parameters_return_400_for_one_field(string query, string field)
    {
        await using var factory = new DvpApiFactory();
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);

        using var response = await bgd.GetAsync($"/api/dashboard/roro?{query}");

        var problem = await Expect.ValidationError(response, field);
        Assert.Single(problem["errors"]!.AsObject());
    }

    [Fact]
    public async Task Custom_period_of_exactly_366_days_is_accepted_and_charted_by_month()
    {
        await using var factory = new DvpApiFactory();
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);

        var custom = await bgd.GetObjectAsync("/api/dashboard/throughput?periodType=custom&from=2025-01-15&to=2026-01-15");
        Assert.Equal("month", (string?)custom["axis"]);
        var monthly = Report(custom, "tp_monthly");
        Assert.Equal(13, Json.Strings(monthly["categories"]).Count);
        Assert.Equal("T1/25", Json.Strings(monthly["categories"])[0]);
        Assert.Equal("Theo tháng 15/01/2025–15/01/2026 · TEU", (string?)monthly["subtitle"]);

        var meta = await bgd.GetObjectAsync("/api/meta");
        Assert.Equal(366, (int)meta["maxCustomDays"]!);
        Assert.Equal(["day", "week", "month", "quarter", "year", "mtd", "qtd", "ytd", "custom"], Json.Strings(meta["periodTypes"]));
        Assert.Equal(["prev", "yoy"], Json.Strings(meta["compareModes"]));
    }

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

    private static List<double?> Series(JsonObject report, string role) =>
        Json.Objects(report["series"]).Single(s => (string?)s["role"] == role)["data"]!.AsArray().Select(v => (double?)v).ToList();
}

/// <summary>Kỳ so sánh thuần (contract v1.7 mục 15.2): tuần 53, 29/02, giữ ngày cuối tháng.</summary>
public sealed class ComparisonRuleTests
{
    private static readonly DateOnly DataStart = new(2025, 1, 1);
    private static readonly DateOnly DataEnd = new(2029, 12, 31);

    [Fact]
    public void Week_53_compares_with_week_52_when_the_previous_iso_year_has_no_week_53()
    {
        var week53 = Period.Resolve(PeriodType.Week, 2026, 53, DataStart, DataEnd)!;
        Assert.Equal(new DateRange(new(2026, 12, 28), new(2027, 1, 3)), week53.Range);

        var yoy = Comparison.For(week53, CompareMode.Yoy);
        Assert.Equal(new DateRange(new(2025, 12, 22), new(2025, 12, 28)), yoy.Range);
        Assert.Equal("Cùng kỳ tuần 52/2025", yoy.Label);
        Assert.Equal(new DateRange(new(2026, 12, 21), new(2026, 12, 27)), Comparison.For(week53, CompareMode.Prev).Range);
        Assert.Null(Period.Resolve(PeriodType.Week, 2025, 53, DataStart, DataEnd));
    }

    [Fact]
    public void Running_week_compares_the_same_weekdays()
    {
        var running = Period.Resolve(PeriodType.Week, 2026, 51, DataStart, new DateOnly(2026, 12, 16))!;
        Assert.True(running.Partial);
        Assert.Equal("Tuần 51/2026 (lũy kế đến 16/12)", running.Label);
        Assert.Equal(new DateRange(new(2025, 12, 15), new(2025, 12, 17)), Comparison.For(running, CompareMode.Yoy).Range);
        Assert.Equal(new DateRange(new(2026, 12, 7), new(2026, 12, 9)), Comparison.For(running, CompareMode.Prev).Range);
    }

    [Fact]
    public void Leap_day_shifts_to_28_february_and_month_ends_stay_month_ends()
    {
        var leapDay = Period.OfDate(PeriodType.Day, new DateOnly(2028, 2, 29), DataStart);
        Assert.Equal(new DateRange(new(2027, 2, 28), new(2027, 2, 28)), Comparison.For(leapDay, CompareMode.Yoy).Range);
        Assert.Equal("Cùng kỳ 28/02/2027", Comparison.For(leapDay, CompareMode.Yoy).Label);
        Assert.Equal(new DateRange(new(2028, 2, 28), new(2028, 2, 28)), Comparison.For(leapDay, CompareMode.Prev).Range);

        var custom = Period.Custom(new DateOnly(2028, 2, 29), new DateOnly(2028, 3, 5));
        Assert.Equal(new DateRange(new(2027, 2, 28), new(2027, 3, 5)), Comparison.For(custom, CompareMode.Yoy).Range);
        Assert.Equal(new DateRange(new(2028, 2, 23), new(2028, 2, 28)), Comparison.For(custom, CompareMode.Prev).Range);

        var march = Period.Resolve(PeriodType.Month, 2026, 3, DataStart, DataEnd)!;
        Assert.Equal(new DateRange(new(2026, 2, 1), new(2026, 2, 28)), Comparison.For(march, CompareMode.Prev).Range);
        var february2028 = Period.Resolve(PeriodType.Month, 2028, 2, DataStart, DataEnd)!;
        Assert.Equal(new DateRange(new(2027, 2, 1), new(2027, 2, 28)), Comparison.For(february2028, CompareMode.Yoy).Range);
        Assert.Equal(new DateRange(new(2028, 1, 1), new(2028, 1, 31)), Comparison.For(february2028, CompareMode.Prev).Range);
        var q2 = Period.Resolve(PeriodType.Quarter, 2026, 2, DataStart, DataEnd)!;
        Assert.Equal(new DateRange(new(2026, 1, 1), new(2026, 3, 31)), Comparison.For(q2, CompareMode.Prev).Range);
        var runningMarch = Period.Resolve(PeriodType.Month, 2028, 3, DataStart, new DateOnly(2028, 3, 30))!;
        Assert.Equal(new DateRange(new(2028, 2, 1), new(2028, 2, 29)), Comparison.For(runningMarch, CompareMode.Prev).Range);
    }

    [Fact]
    public void Ytd_has_no_previous_period()
    {
        var ytd = Period.OfDate(PeriodType.Ytd, new DateOnly(2026, 2, 15), DataStart);
        Assert.False(Comparison.Supports(PeriodType.Ytd, CompareMode.Prev));
        Assert.Throws<InvalidOperationException>(() => Comparison.For(ytd, CompareMode.Prev));
    }
}
