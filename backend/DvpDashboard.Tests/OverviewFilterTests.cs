using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc #3 và cảnh báo theo quyền (contract v1.1 mục 8).</summary>
public sealed class OverviewFilterTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    public static TheoryData<string> ViewerAccounts => new() { Demo.Bgd, Demo.KhaiThac, Demo.KyThuat, Demo.TaiChinh, Demo.NhanSu };

    private async Task<JsonObject> OverviewAsync(string userName)
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(userName, factory.DemoPassword);
        return await session.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}");
    }

    [Theory]
    [MemberData(nameof(ViewerAccounts))]
    public async Task Overview_keeps_only_kpis_reports_and_alerts_the_viewer_may_see(string userName)
    {
        var account = Demo.Get(userName);
        var overview = await OverviewAsync(userName);

        Assert.Equal(account.OverviewKpis.Order(), Json.KpiCodes(overview).Order());

        var reports = Json.ReportIds(overview);
        Assert.Equal(account.Tabs.Contains("throughput"), reports.Contains("ov_teu"));
        Assert.Equal(account.Tabs.Contains("finance"), reports.Contains("ov_profit"));

        var alerts = Json.Alerts(overview);
        // Mọi cảnh báo trỏ về một màn người xem được mở.
        Assert.All(alerts, a => Assert.Contains((string)a["tab"]!, account.Tabs));
        // Phạm vi "own": target null nên không có cảnh báo KPI nhân sự; hai KPI trộn sản lượng bị bỏ.
        if (account.WorkforceScope == "own")
            Assert.DoesNotContain(alerts, a => (string?)a["tab"] == "workforce");

        var blockAlerts = alerts.Where(a => (string?)a["reportId"] is "op_yard" or "op_cranes").ToList();
        if (account.Tabs.Contains("operations"))
        {
            // Tháng 11/2026 có khu A quá tải và cẩu QC06 năng suất thấp: phải thấy cả hai loại, nếu không nhánh lọc chưa từng chạy.
            Assert.Contains(blockAlerts, a => (string?)a["reportId"] == "op_yard");
            Assert.Contains(blockAlerts, a => (string?)a["reportId"] == "op_cranes");
        }
        else
        {
            Assert.Empty(blockAlerts);
            Assert.DoesNotContain(alerts, a => (string?)a["tab"] == "operations");
        }
    }

    [Fact]
    public async Task Finance_head_gets_cost_and_margin_alerts()
    {
        var alerts = Json.Alerts(await OverviewAsync(Demo.TaiChinh));

        Assert.Contains(alerts, a => (string?)a["kpiCode"] == "cost" && (string?)a["title"] == "Chi phí");
        Assert.Contains(alerts, a => (string?)a["kpiCode"] == "margin" && (string?)a["title"] == "Biên lợi nhuận");
    }

    [Fact]
    public async Task Technical_head_gets_no_finance_alerts()
    {
        // Tập KPI tài chính lấy từ chính màn Tài chính của bgd, không chép tay danh sách.
        using var bgd = new ApiSession(factory);
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var financeKpis = Json.KpiCodes(await bgd.GetObjectAsync($"/api/dashboard/finance?{Demo.Nov2026}"));
        var bgdAlerts = Json.Alerts(await bgd.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}"));
        Assert.Contains(bgdAlerts, a => (string?)a["tab"] == "finance");

        var alerts = Json.Alerts(await OverviewAsync(Demo.KyThuat));

        Assert.NotEmpty(alerts);
        Assert.DoesNotContain(alerts, a => (string?)a["tab"] == "finance");
        Assert.DoesNotContain(alerts, a => financeKpis.Contains((string?)a["kpiCode"] ?? ""));
    }
}
