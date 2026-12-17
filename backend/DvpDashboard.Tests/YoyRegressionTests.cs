using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #12, hồi quy V2: so cùng kỳ tháng 2/2025 phải gồm cả ngày 29/02/2024.
/// Từ phase 2 màn Sản lượng đọc số TOS đã đồng bộ, nên dựng số bằng TOS giả thay vì bộ sinh mock.
/// </summary>
public sealed class YoyRegressionTests
{
    [Fact]
    public async Task February_2025_yoy_previous_equals_february_2024_actual()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2024-02-10", "FEB24A", "DS", "2", 100)
            .Move("2024-02-29", "FEB24B", "LD", "4", 7) // chỉ có ở năm nhuận: mất ngày này là sai 14 TEU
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
