using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DvpDashboard.Api.Modules.Reporting.Public;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// AlertDto, KPI target (contract v1.10): không ngưỡng tự đặt, không cảnh báo, KPI không đánh giá tốt/xấu.
/// Dữ liệu: <see cref="SyncedPortFixture"/> (tỷ lệ rỗng 40%, chiếm dụng cầu bến 75% ở tháng 11/2026: trước v1.10 là 2 cảnh báo).
/// </summary>
public sealed class AlertContractTests(SyncedPortFixture fixture) : IClassFixture<SyncedPortFixture>
{
    private async Task<(ApiSession Session, List<JsonObject> Alerts)> BgdAlertsAsync()
    {
        var session = new ApiSession(fixture.Factory);
        await session.LoginAsync(Demo.Bgd, fixture.DemoPassword);
        var alerts = Json.Alerts(await session.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}"));
        return (session, alerts);
    }

    /// <summary>Contract v1.10: không KPI nào có ngưỡng (25%, 70% là số tự đặt đã bỏ), nên không màn nào có cảnh báo.</summary>
    [Fact]
    public async Task No_kpi_has_a_threshold_and_no_tab_raises_alerts()
    {
        Assert.All(KpiRegistry.All, def => Assert.Null(def.Threshold));

        using var session = new ApiSession(fixture.Factory);
        await session.LoginAsync(Demo.Bgd, fixture.DemoPassword);
        foreach (var tab in Demo.DashboardTabs)
            Assert.Empty(Json.Alerts(await session.GetObjectAsync($"/api/dashboard/{tab}?{Demo.Nov2026}")));
    }

    /// <summary>KPI không có ngưỡng: không target, không đánh giá tốt/xấu (contract v1.6 mục 8).</summary>
    [Fact]
    public async Task Kpis_without_threshold_have_no_target_and_no_status()
    {
        using var session = new ApiSession(fixture.Factory);
        await session.LoginAsync(Demo.Bgd, fixture.DemoPassword);

        foreach (var tab in Demo.DashboardTabs)
        {
            var dashboard = await session.GetObjectAsync($"/api/dashboard/{tab}?{Demo.Nov2026}");
            Assert.Equal("yoy", (string?)dashboard["compare"]);
            Assert.False((bool)dashboard["simulated"]!);
            foreach (var kpi in Json.Objects(dashboard["kpis"]))
            {
                Assert.Equal("tos", (string?)kpi["source"]);
                Assert.Null((double?)kpi["target"]);
                Assert.Null((string?)kpi["targetSource"]);
                Assert.Equal("none", (string?)kpi["status"]);
            }
        }
    }

    private static string Vi(double value, int decimals) =>
        value.ToString("N" + decimals, new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." });
}
