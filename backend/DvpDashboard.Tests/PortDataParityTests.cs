using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Mock;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>Hai bản API, một đọc DB SQLite, một đọc bộ sinh mock trong bộ nhớ.</summary>
public sealed class PortDataParityFixture : IAsyncLifetime
{
    public DvpApiFactory Database { get; } = new();
    public DvpApiFactory Mock { get; } = new() { UseMockPortData = true };

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await Database.DisposeAsync();
        await Mock.DisposeAsync();
    }
}

/// <summary>
/// Chuyển sang SQLite không được đổi một con số nào: response của mỗi màn đọc từ DB phải trùng từng byte với bản mock,
/// cho cả người xem toàn cảng lẫn người chỉ xem phòng mình.
/// </summary>
public sealed class PortDataParityTests(PortDataParityFixture fixture) : IClassFixture<PortDataParityFixture>
{
    public static TheoryData<string, string, string> Cases()
    {
        var data = new TheoryData<string, string, string>();
        string[] periods = [$"{Demo.Nov2026}&compare=plan", "periodType=quarter&year=2025&index=1&compare=yoy", "periodType=year&year=2024&compare=plan"];
        foreach (var tab in Demo.Tabs)
            foreach (var period in periods)
                data.Add(Demo.Bgd, tab, period);
        foreach (var period in periods)
        {
            data.Add(Demo.KyThuat, "workforce", period);
            data.Add(Demo.KyThuat, "overview", period);
        }
        return data;
    }

    [Fact]
    public void Each_api_reads_the_intended_source()
    {
        Assert.IsType<EfPortDataSource>(fixture.Database.Services.GetRequiredService<IPortDataSource>());
        Assert.IsType<MockPortDataSource>(fixture.Mock.Services.GetRequiredService<IPortDataSource>());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Database_response_equals_mock_response(string userName, string tab, string period)
    {
        var url = $"/api/dashboard/{tab}?{period}";
        var fromDatabase = await FetchAsync(fixture.Database, userName, url);
        var fromMock = await FetchAsync(fixture.Mock, userName, url);
        Assert.Equal(fromMock, fromDatabase);
    }

    private static async Task<string> FetchAsync(DvpApiFactory factory, string userName, string url)
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(userName, factory.DemoPassword);
        using var response = await session.GetAsync(url);
        await Expect.Status(response, System.Net.HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }
}
