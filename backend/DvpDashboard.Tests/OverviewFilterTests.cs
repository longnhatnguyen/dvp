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
    public async Task Overview_keeps_only_kpis_and_reports_the_viewer_may_see_and_no_alerts(string userName)
    {
        var account = Demo.Get(userName);
        var overview = await OverviewAsync(userName);

        Assert.Equal(account.OverviewKpis.Order(), Json.KpiCodes(overview).Order());
        Assert.Equal(account.Tabs.Contains("throughput") ? ["ov_teu", "ov_roro_units"] : [], Json.ReportIds(overview));

        // Contract v1.10: không còn ngưỡng nên không có cảnh báo, với mọi vai trò.
        Assert.Empty(Json.Alerts(overview));
    }
}
