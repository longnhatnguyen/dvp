using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DvpDashboard.Api.Kpi;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// AlertDto (contract v1.6 mục 8): chỉ còn cảnh báo KPI vượt ngưỡng cố định, số khớp ô KPI, chênh lệch KPI % ghi bằng điểm %.
/// Dữ liệu: <see cref="SyncedPortFixture"/> (tỷ lệ rỗng 40%, chiếm dụng cầu bến 75% ở tháng 11/2026).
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

    [Fact]
    public async Task Only_fixed_threshold_kpis_raise_alerts_with_numbers_matching_their_kpi_tile()
    {
        var (session, alerts) = await BgdAlertsAsync();
        using var _ = session;

        // Cả 2 mức (cảnh báo, nghiêm trọng) đều phải xuất hiện, nếu không test chỉ chứng minh một nửa quy tắc.
        Assert.Equal(["empty_ratio", "berth_occupancy"], alerts.Select(a => (string?)a["kpiCode"]));
        Assert.Equal(["critical", "warning"], alerts.Select(a => (string?)a["severity"]));

        foreach (var alert in alerts)
        {
            var code = (string)alert["kpiCode"]!;
            var def = KpiRegistry.Get(code);
            Assert.NotNull(def.Threshold);
            Assert.Null((string?)alert["reportId"]);
            Assert.Equal("threshold", (string?)alert["referenceKind"]);
            Assert.Equal("tos", (string?)alert["source"]);
            Assert.Equal(def.Unit, (string?)alert["unit"]);
            Assert.Equal(def.Format, (string?)alert["format"]);
            Assert.Equal(def.Decimals, (int?)alert["decimals"]);

            // value/reference khớp ô KPI cùng mã ở màn gốc của nó.
            var tile = Json.Kpi(await session.GetObjectAsync($"/api/dashboard/{alert["tab"]}?{Demo.Nov2026}"), code);
            Assert.Equal((double?)tile["value"], (double?)alert["value"]);
            Assert.Equal((double?)tile["target"], (double?)alert["reference"]);
            Assert.Equal("fixed", (string?)tile["targetSource"]);
            Assert.Equal("Ngưỡng", (string?)tile["targetLabel"]);
            Assert.Equal((string?)alert["severity"], (string?)tile["status"]);
        }
        Assert.Equal(40, (double?)alerts[0]["value"]);
        Assert.Equal(75, (double?)alerts[1]["value"]);
    }

    /// <summary>KPI không có ngưỡng: không target, không đánh giá tốt/xấu (contract v1.6 mục 8).</summary>
    [Fact]
    public async Task Kpis_without_threshold_have_no_target_and_no_status()
    {
        using var session = new ApiSession(fixture.Factory);
        await session.LoginAsync(Demo.Bgd, fixture.DemoPassword);

        foreach (var tab in Demo.Tabs)
        {
            var dashboard = await session.GetObjectAsync($"/api/dashboard/{tab}?{Demo.Nov2026}");
            Assert.Equal("yoy", (string?)dashboard["compare"]);
            Assert.False((bool)dashboard["simulated"]!);
            foreach (var kpi in Json.Objects(dashboard["kpis"]))
            {
                Assert.Equal("tos", (string?)kpi["source"]);
                if (KpiRegistry.Get((string)kpi["code"]!).Threshold is not null) continue;
                Assert.Null((double?)kpi["target"]);
                Assert.Null((string?)kpi["targetSource"]);
                Assert.Equal("none", (string?)kpi["status"]);
            }
        }
    }

    [Fact]
    public async Task Percent_alert_states_gap_in_percentage_points()
    {
        var (session, alerts) = await BgdAlertsAsync();
        using var _ = session;
        var empty = alerts.Single(a => (string?)a["kpiCode"] == "empty_ratio");
        var detail = (string)empty["detail"]!;
        var value = (double)empty["value"]!;
        var reference = (double)empty["reference"]!;

        // Ví dụ contract: "40,0% · ngưỡng 25,0% (+15,0 điểm %)".
        var match = Regex.Match(detail, @"\(([+−])(\d+,\d) điểm %\)$");
        Assert.True(match.Success, $"detail của tỷ lệ rỗng phải ghi chênh lệch bằng điểm %: \"{detail}\"");
        var points = double.Parse(match.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        var expected = Math.Round(value, 1, MidpointRounding.AwayFromZero) - Math.Round(reference, 1, MidpointRounding.AwayFromZero);
        Assert.Equal(expected >= 0 ? "+" : "−", match.Groups[1].Value);
        Assert.Equal(Math.Abs(expected), points, 1);
        Assert.StartsWith($"{Vi(value, 1)}% · ngưỡng {Vi(reference, 1)}%", detail);
    }

    private static string Vi(double value, int decimals) =>
        value.ToString("N" + decimals, new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." });
}
