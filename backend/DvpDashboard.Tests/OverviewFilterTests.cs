using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #3 và cảnh báo theo quyền (contract v1.6 mục 8). Dữ liệu: <see cref="SyncedPortFixture"/>, tháng 11/2026 có
/// cảnh báo tỷ lệ rỗng (màn Sản lượng) và chiếm dụng cầu bến (màn Khai thác).
/// </summary>
public sealed class OverviewFilterTests(SyncedPortFixture fixture) : IClassFixture<SyncedPortFixture>
{
    public static TheoryData<string> ViewerAccounts => new() { Demo.Bgd, Demo.KhaiThac, Demo.KyThuat, Demo.TaiChinh, Demo.NhanSu };

    private async Task<JsonObject> OverviewAsync(string userName)
    {
        using var session = new ApiSession(fixture.Factory);
        await session.LoginAsync(userName, fixture.DemoPassword);
        return await session.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}");
    }

    [Theory]
    [MemberData(nameof(ViewerAccounts))]
    public async Task Overview_keeps_only_kpis_reports_and_alerts_the_viewer_may_see(string userName)
    {
        var account = Demo.Get(userName);
        var overview = await OverviewAsync(userName);

        Assert.Equal(account.OverviewKpis.Order(), Json.KpiCodes(overview).Order());
        Assert.Equal(account.Tabs.Contains("throughput") ? ["ov_teu", "ov_roro_units"] : [], Json.ReportIds(overview));

        var alerts = Json.Alerts(overview);
        // Mọi cảnh báo trỏ về một màn người xem được mở; có quyền thì phải thấy, nếu không nhánh lọc chưa từng chạy.
        Assert.All(alerts, a => Assert.Contains((string)a["tab"]!, account.Tabs));
        Assert.Equal(account.Tabs.Contains("throughput"), alerts.Any(a => (string?)a["kpiCode"] == "empty_ratio"));
        Assert.Equal(account.Tabs.Contains("operations"), alerts.Any(a => (string?)a["kpiCode"] == "berth_occupancy"));
        Assert.DoesNotContain(alerts, a => (string?)a["tab"] == "workforce");
    }

    [Fact]
    public async Task Technical_head_gets_the_operations_alert_but_not_the_throughput_alert()
    {
        var alerts = Json.Alerts(await OverviewAsync(Demo.KyThuat));

        Assert.Equal(["berth_occupancy"], alerts.Select(a => (string?)a["kpiCode"]));
    }
}
