using DvpDashboard.Api.Data;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc #12, hồi quy V2: so cùng kỳ tháng 2/2025 phải gồm cả ngày 29/02/2024.</summary>
public sealed class YoyRegressionTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    [Fact]
    public async Task February_2025_yoy_previous_equals_february_2024_actual()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);

        var feb2025 = await session.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2025&index=2&compare=yoy");
        var feb2024 = await session.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2024&index=2&compare=plan");

        var previous = (double?)Json.Kpi(feb2025, "teu")["previous"];
        var actual2024 = (double?)Json.Kpi(feb2024, "teu")["value"];
        Assert.NotNull(previous);
        Assert.Equal(actual2024, previous);

        var data = factory.Services.GetRequiredService<IPortDataSource>();
        var expected = data.VesselCalls.Where(c => c.Date.Year == 2024 && c.Date.Month == 2).Sum(c => c.Teu);
        Assert.Contains(data.VesselCalls, c => c.Date == new DateOnly(2024, 2, 29));
        Assert.Equal(expected, previous!.Value, 3);
    }
}
