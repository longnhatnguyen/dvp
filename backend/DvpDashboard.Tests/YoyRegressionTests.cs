using System.Net;
using DvpDashboard.Api.Data.Mock;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc #12, hồi quy V2: so cùng kỳ tháng 2/2025 phải gồm cả ngày 29/02/2024.</summary>
public sealed class YoyRegressionTests
{
    /// <summary>
    /// Chốt chặn chính của V2. Phải chạy trên số lọc theo NGÀY: số TOS gom theo tháng ghi nhận (ngày đầu tháng) nên không bao giờ
    /// rơi mất 29/02, có làm hỏng <c>DateRange.ShiftYears</c> thì test TOS vẫn xanh. Màn Khai thác (mock) lọc lượt tàu theo
    /// <c>Date</c>: lùi T2/2025 thành 01–28/02/2024 là mất các lượt ngày 29/02 và năng suất bến (bph) đổi.
    /// Đã kiểm bằng mutation: đổi ShiftYears thành <c>new(Start.AddYears(years), End.AddYears(years))</c> thì test này đỏ.
    /// </summary>
    [Fact]
    public async Task February_2025_yoy_previous_includes_29_february_2024_on_a_day_filtered_kpi()
    {
        var data = new MockPortDataSource();
        var feb2024 = data.VesselCalls.Where(c => c.Date.Year == 2024 && c.Date.Month == 2).ToList();
        Assert.Contains(feb2024, c => c.Date.Day == 29);
        var expected = feb2024.Sum(c => c.Moves) / feb2024.Sum(c => c.BerthHours);
        var to28 = feb2024.Where(c => c.Date.Day <= 28).ToList();
        var withoutLeapDay = to28.Sum(c => c.Moves) / to28.Sum(c => c.BerthHours);
        // Mất ngày 29/02 phải làm số đổi thấy được, không thì test này không chặn được gì.
        Assert.True(Math.Abs(expected - withoutLeapDay) > 0.001, $"bph 01–29/02 = {expected}, 01–28/02 = {withoutLeapDay}");

        await using var factory = new DvpApiFactory();
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var feb2025 = await session.GetObjectAsync("/api/dashboard/operations?periodType=month&year=2025&index=2&compare=yoy");
        var feb2024Actual = await session.GetObjectAsync("/api/dashboard/operations?periodType=month&year=2024&index=2&compare=plan");

        var previous = (double?)Json.Kpi(feb2025, "bph")["previous"];
        Assert.NotNull(previous);
        Assert.Equal(expected, previous!.Value, 3);
        Assert.Equal((double?)Json.Kpi(feb2024Actual, "bph")["value"], previous);
    }

    /// <summary>Số TOS: so cùng kỳ T2/2025 lấy đúng số đã đồng bộ của T2/2024 (gom theo kỳ ghi nhận của chuyến).</summary>
    [Fact]
    public async Task February_2025_yoy_previous_reads_the_synced_numbers_of_february_2024()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2024-02-10", "FEB24A", "DS", "2", 100)
            .Move("2024-02-29", "FEB24B", "LD", "4", 7)
            .Ship("FEB24A", atd: "2024-02-11 06:00")
            .Ship("FEB24B", atd: "2024-02-29 20:00")
            .Move("2025-02-12", "FEB25A", "DS", "2", 40)
            .Ship("FEB25A", atd: "2025-02-13 06:00");
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Admin, factory.DemoPassword);
        using (var sync = await session.PostAsync("/api/sync/tos", new { from = "2024-02-01", to = "2025-02-28" }))
            await Expect.Status(sync, HttpStatusCode.OK);

        using var viewer = new ApiSession(factory);
        await viewer.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var feb2025 = await viewer.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2025&index=2&compare=yoy");
        var feb2024 = await viewer.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2024&index=2&compare=plan");

        var previous = (double?)Json.Kpi(feb2025, "teu")["previous"];
        var actual2024 = (double?)Json.Kpi(feb2024, "teu")["value"];
        Assert.Equal(114, actual2024);
        Assert.Equal(actual2024, previous);
        Assert.Equal(40, (double?)Json.Kpi(feb2025, "teu")["value"]);
    }
}
