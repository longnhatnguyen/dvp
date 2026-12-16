using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DvpDashboard.Api.Kpi;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>AlertDto v1.1 (contract mục 8) và định dạng số tiền trong detail (mục 11).</summary>
public sealed class AlertContractTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private async Task<(ApiSession Session, List<JsonObject> Alerts)> BgdAlertsAsync()
    {
        var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var alerts = Json.Alerts(await session.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}"));
        return (session, alerts);
    }

    [Fact]
    public async Task Kpi_alerts_carry_numbers_matching_their_kpi_tile()
    {
        var (session, alerts) = await BgdAlertsAsync();
        using var _ = session;
        var kpiAlerts = alerts.Where(a => a["kpiCode"] is not null).ToList();

        // Cả hai nhánh referenceKind phải được thử, nếu không test chỉ chứng minh một nửa quy tắc.
        Assert.Contains(kpiAlerts, a => (string?)a["referenceKind"] == "plan");
        Assert.Contains(kpiAlerts, a => (string?)a["referenceKind"] == "threshold");

        foreach (var alert in kpiAlerts)
        {
            var code = (string)alert["kpiCode"]!;
            var def = KpiRegistry.Get(code);
            Assert.Null((string?)alert["reportId"]);
            Assert.Equal(def.TargetKind == TargetKind.Plan ? "plan" : "threshold", (string?)alert["referenceKind"]);
            Assert.Equal(def.Unit, (string?)alert["unit"]);
            Assert.Equal(def.Format, (string?)alert["format"]);
            Assert.Equal(def.Decimals, (int?)alert["decimals"]);
            Assert.Contains((string?)alert["severity"], new[] { "warning", "critical" });

            // value/reference khớp ô KPI cùng mã ở màn gốc của nó.
            var tile = Json.Kpi(await session.GetObjectAsync($"/api/dashboard/{alert["tab"]}?{Demo.Nov2026}"), code);
            Assert.Equal((double?)tile["value"], (double?)alert["value"]);
            Assert.Equal((double?)tile["target"], (double?)alert["reference"]);
        }
    }

    [Theory]
    [InlineData("op_yard", "%", "percent")]
    [InlineData("op_cranes", "moves/giờ", "number")]
    public async Task Report_alerts_carry_threshold_numbers_matching_their_report(string reportId, string unit, string format)
    {
        var (session, alerts) = await BgdAlertsAsync();
        using var _ = session;
        var reportAlerts = alerts.Where(a => (string?)a["reportId"] == reportId).ToList();
        Assert.NotEmpty(reportAlerts);

        var operations = await session.GetObjectAsync($"/api/dashboard/operations?{Demo.Nov2026}");
        var report = Json.Objects(operations["reports"]).Single(r => (string?)r["id"] == reportId);
        var reportValues = Json.Objects(report["series"]).First()["data"]!.AsArray().Select(v => (double?)v).ToList();

        foreach (var alert in reportAlerts)
        {
            Assert.Null((string?)alert["kpiCode"]);
            Assert.Equal("operations", (string?)alert["tab"]);
            Assert.Equal("threshold", (string?)alert["referenceKind"]);
            Assert.Equal(unit, (string?)alert["unit"]);
            Assert.Equal(format, (string?)alert["format"]);
            Assert.Equal(1, (int?)alert["decimals"]);
            var value = (double?)alert["value"];
            var reference = (double?)alert["reference"];
            Assert.NotNull(value);
            Assert.NotNull(reference);
            // Khu bãi: vượt ngưỡng 85%. Cẩu: dưới 90% chỉ tiêu.
            Assert.True(reportId == "op_yard" ? value > reference : value < reference * 0.9,
                $"{reportId}: value {value}, reference {reference}");
            Assert.Contains(reportValues, v => v is not null && Math.Abs(v.Value - value!.Value) < 0.001);
        }
    }

    [Fact]
    public async Task Margin_alert_states_gap_in_percentage_points()
    {
        var (session, alerts) = await BgdAlertsAsync();
        using var _ = session;
        var margin = alerts.Single(a => (string?)a["kpiCode"] == "margin");
        var detail = (string)margin["detail"]!;
        var value = (double)margin["value"]!;
        var reference = (double)margin["reference"]!;

        // Ví dụ contract: "37,6% · kế hoạch 39,9% (−2,3 điểm %)".
        var match = Regex.Match(detail, @"\(([+−])(\d+,\d) điểm %\)$");
        Assert.True(match.Success, $"detail của Biên lợi nhuận phải ghi chênh lệch bằng điểm %: \"{detail}\"");
        var points = double.Parse(match.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        var expected = Math.Round(value, 1, MidpointRounding.AwayFromZero) - Math.Round(reference, 1, MidpointRounding.AwayFromZero);
        Assert.Equal(expected >= 0 ? "+" : "−", match.Groups[1].Value);
        Assert.Equal(Math.Abs(expected), points, 1);
        Assert.StartsWith($"{Vi(value, 1)}% · kế hoạch {Vi(reference, 1)}%", detail);
    }

    [Fact]
    public async Task Currency_alert_uses_relative_gap_and_billion_million_format()
    {
        var (session, alerts) = await BgdAlertsAsync();
        using var _ = session;
        var cost = alerts.Single(a => (string?)a["kpiCode"] == "cost");
        var detail = (string)cost["detail"]!;

        Assert.DoesNotContain("điểm %", detail);
        Assert.Matches(@"\([+−]\d+,\d%\)$", detail);
        Assert.StartsWith($"{Currency((double)cost["value"]!)} · kế hoạch {Currency((double)cost["reference"]!)}", detail);
    }

    /// <summary>Contract mục 11, viết lại độc lập với Kpi/ValueFormat.cs.</summary>
    private static string Currency(double value)
    {
        var abs = Math.Abs(value);
        if (abs < 1e6) return Vi(value, 0) + " đ";
        var (scaled, unit) = abs >= 1e9 ? (value / 1e9, "tỷ") : (value / 1e6, "triệu");
        return Vi(scaled, Math.Abs(scaled) < 9.995 ? 2 : 1) + " " + unit;
    }

    private static string Vi(double value, int decimals) =>
        value.ToString("N" + decimals, new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." });
}
