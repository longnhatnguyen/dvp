using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Contract v1.9 mục 8 "Lọc theo quyền", test bắt buộc mục 16 #4 (không lộ), #5 (actions), #10 (danh mục ↔ code).
/// Chạy trên TOS giả đã đồng bộ, tháng 11/2026. Từ contract v1.10 không còn cảnh báo (bỏ ngưỡng tự đặt).
/// </summary>
public sealed class RbacDashboardTests(SyncedPortFixture fixture) : IClassFixture<SyncedPortFixture>
{
    private static readonly string[] OverviewKpis = ["teu", "vessel_calls", "bph", "port_stay", "roro_units", "roro_tonnes"];

    [Fact]
    public async Task Only_monthly_throughput_report_shows_that_report_and_nothing_else()
    {
        using var user = await Rbac.UserWithAsync(fixture.Factory, "chi.tpmonthly", null, "container.tp_monthly.view");
        var me = await user.MeAsync();
        Assert.Equal(["overview", "throughput"], Json.Strings(me["tabs"]));
        Assert.Equal(["container"], Json.Strings(me["modules"]));
        Assert.Equal(["container.tp_monthly.view"], Json.Strings(me["permissions"]));

        var (throughput, throughputText) = await DashboardAsync(user, "throughput");
        Assert.Equal(["tp_monthly"], Json.ReportIds(throughput));
        Assert.Empty(Json.KpiCodes(throughput));
        AssertNoLeak(throughputText, allowed: ["tp_monthly", "teu"]); // "teu": kpiCode của chính tp_monthly

        var (overview, overviewText) = await DashboardAsync(user, "overview");
        Assert.Equal(["ov_teu"], Json.ReportIds(overview));
        Assert.Empty(Json.KpiCodes(overview));
        Assert.Empty(Json.Alerts(overview));
        AssertNoLeak(overviewText, allowed: ["ov_teu", "teu"]);

        foreach (var tab in new[] { "roro", "operations", "workforce", "finance" })
        {
            using var response = await user.GetAsync($"/api/dashboard/{tab}?{Demo.Nov2026}");
            await Expect.Problem(response, HttpStatusCode.Forbidden, "forbidden_tab");
        }
    }

    [Fact]
    public async Task Only_throughput_summary_shows_its_kpis_but_no_report()
    {
        using var user = await Rbac.UserWithAsync(fixture.Factory, "chi.tpsummary", null, "container.tp_summary.view");

        var (overview, overviewText) = await DashboardAsync(user, "overview");
        Assert.Equal(["teu", "vessel_calls"], Json.KpiCodes(overview));
        Assert.Empty(Json.ReportIds(overview));
        Assert.Empty(Json.Alerts(overview)); // Contract v1.10: không cảnh báo.
        AssertNoLeak(overviewText, allowed: ["teu", "vessel_calls"]);

        var (throughput, throughputText) = await DashboardAsync(user, "throughput");
        Assert.Equal(["teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio"], Json.KpiCodes(throughput));
        Assert.Empty(Json.ReportIds(throughput));
        AssertNoLeak(throughputText, allowed: ["teu", "vessel_calls", "boxes", "teu_per_call", "empty_ratio"]);
    }

    [Fact]
    public async Task Operations_summary_alone_gives_its_kpis_on_overview_without_throughput()
    {
        using var user = await Rbac.UserWithAsync(fixture.Factory, "chi.opsummary", null, "container.op_summary.view");
        var (overview, text) = await DashboardAsync(user, "overview");
        Assert.Equal(["bph", "port_stay"], Json.KpiCodes(overview));
        Assert.Empty(Json.Alerts(overview)); // Contract v1.10: không cảnh báo.
        AssertNoLeak(text, allowed: ["bph", "port_stay"]);
        using var throughput = await user.GetAsync($"/api/dashboard/throughput?{Demo.Nov2026}");
        await Expect.Problem(throughput, HttpStatusCode.Forbidden, "forbidden_tab");
    }

    [Fact]
    public async Task Finance_or_hr_only_user_has_an_empty_overview()
    {
        using var user = await Rbac.UserWithAsync(fixture.Factory, "chi.taichinh", null, Rbac.LeavesOf("finance."));
        var (overview, text) = await DashboardAsync(user, "overview");
        Assert.Empty(Json.KpiCodes(overview));
        Assert.Empty(Json.ReportIds(overview));
        Assert.Empty(Json.Alerts(overview));
        AssertNoLeak(text, allowed: []);
        var (finance, _) = await DashboardAsync(user, "finance");
        Assert.Equal(["revenue", "revenue_per_teu"], Json.KpiCodes(finance));
        Assert.Equal(["fn_revenue", "fn_unit"], Json.ReportIds(finance));
    }

    [Fact]
    public async Task Hr_reports_need_scope_all_and_own_scope_stays_empty()
    {
        using var own = await Rbac.UserWithAsync(fixture.Factory, "hr.own", "KTVT", [.. Rbac.LeavesOf("hr."), Rbac.ScopeOwn]);
        var (workforce, text) = await DashboardAsync(own, "workforce");
        Assert.Empty(Json.KpiCodes(workforce));
        Assert.Empty(Json.ReportIds(workforce));
        Assert.Equal("KTVT", (string?)workforce["scope"]?["departmentCode"]);
        AssertNoLeak(text, allowed: []);

        using var all = await Rbac.UserWithAsync(fixture.Factory, "hr.all.headcount", null, Rbac.ScopeAll, "hr.wf_headcount.view");
        var (allWorkforce, _) = await DashboardAsync(all, "workforce");
        Assert.Empty(Json.KpiCodes(allWorkforce)); // thiếu hr.wf_summary.view
        Assert.Equal(["wf_headcount"], Json.ReportIds(allWorkforce));
    }

    /// <summary>Test bắt buộc #5: nút tải theo mã export; ov_teu theo container.tp_monthly.export.</summary>
    [Fact]
    public async Task Report_actions_follow_export_codes()
    {
        using var user = await Rbac.UserWithAsync(fixture.Factory, "actions.mix", null,
            "container.tp_monthly.view", "container.tp_monthly.export", "container.tp_mix.view", "roro.rr_units.view");

        var (throughput, _) = await DashboardAsync(user, "throughput");
        Assert.Equal(["view", "export"], Actions(throughput, "tp_monthly"));
        Assert.Equal(["view"], Actions(throughput, "tp_mix"));

        var (overview, _) = await DashboardAsync(user, "overview");
        Assert.Equal(["view", "export"], Actions(overview, "ov_teu"));
        Assert.Equal(["view"], Actions(overview, "ov_roro_units"));

        var (roro, _) = await DashboardAsync(user, "roro");
        Assert.Equal(["rr_units"], Json.ReportIds(roro));
        Assert.Equal(["view"], Actions(roro, "rr_units"));
    }

    /// <summary>
    /// Test bắt buộc #10: người toàn quyền (Ban Giám đốc) ở mọi màn: mọi báo cáo dựng ra có nút trong cây quyền và ngược lại;
    /// mọi KPI có màn gốc mang nút summary.
    /// </summary>
    [Fact]
    public async Task Catalog_matches_reports_and_kpis_the_code_builds()
    {
        using var admin = new ApiSession(fixture.Factory);
        await admin.LoginAsync(Demo.Admin, fixture.DemoPassword);
        var tree = await admin.GetObjectAsync("/api/admin/permissions");
        var screens = Json.Objects(tree["modules"]).SelectMany(m => Json.Objects(m["screens"])).ToList();
        // v1.19: id thẻ của 2 module Điều hành = mã gốc thay "." bằng "_" (opc.pd_plan → opc_pd_plan), module cũ = phần sau module.
        string ReportId(JsonObject node) => (string)node["code"]! is var code && code.StartsWith("op", StringComparison.Ordinal) && code[3] == '.'
            ? code.Replace('.', '_') : code.Split('.')[1];

        using var bgd = new ApiSession(fixture.Factory);
        await bgd.LoginAsync(Demo.Bgd, fixture.DemoPassword);
        // Màn Hiện tại (live) có khối riêng (vessels, trucks) và thẻ so sánh tách 2 id: kiểm ở OpsLiveTests.
        foreach (var tab in Demo.DashboardTabs)
        {
            var (dashboard, _) = await DashboardAsync(bgd, tab);
            var expected = tab == "overview"
                ? ["ov_teu", "ov_roro_units"]
                : Json.Objects(screens.Single(s => (string?)s["code"] == tab)["reports"]).Select(ReportId)
                    .Where(id => !id.EndsWith("_summary", StringComparison.Ordinal)).ToList();
            Assert.Equal(expected, Json.ReportIds(dashboard));

            foreach (var kpi in Json.Objects(dashboard["kpis"]))
            {
                var home = screens.Single(s => (string?)s["code"] == (string?)kpi["tab"]);
                Assert.Contains(Json.Objects(home["reports"]), r => ReportId(r).EndsWith("_summary", StringComparison.Ordinal));
            }
        }
    }

    private async Task<(JsonObject Dashboard, string Text)> DashboardAsync(ApiSession session, string tab)
    {
        using var response = await session.GetAsync($"/api/dashboard/{tab}?{Demo.Nov2026}");
        await Expect.Status(response, HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        return (JsonNode.Parse(text)!.AsObject(), text);
    }

    private static List<string> Actions(JsonObject dashboard, string reportId) =>
        Json.Strings(Json.Objects(dashboard["reports"]).Single(r => (string?)r["id"] == reportId)["actions"]);

    /// <summary>Tìm chuỗi trên toàn bộ JSON (mã đều là ASCII nên không bị escape \uXXXX): không id báo cáo hay mã KPI nào ngoài quyền.</summary>
    private static void AssertNoLeak(string json, string[] allowed)
    {
        foreach (var code in Rbac.ReportIds.Concat(Rbac.KpiCodes).Except(allowed))
            Assert.DoesNotContain($"\"{code}\"", json, StringComparison.Ordinal);
    }
}
