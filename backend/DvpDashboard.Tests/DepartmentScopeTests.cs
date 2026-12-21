using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Reporting;
using DvpDashboard.Api.Modules.Reporting.Kpi;
using DvpDashboard.Api.Modules.Shared;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #4 (lọc phòng), #5 (xem toàn bộ), #6 (hồi quy A1: không lộ response giữa người dùng), theo contract v1.6 mục 8:
/// chấm công TOS không có phòng ban, nên người chỉ xem phòng mình (<c>hr.scope.own</c>) không nhận số nhân sự nào, chỉ nhận
/// <c>scope</c> để giao diện giải thích. Người xem mọi phòng nhận số toàn cảng. Số kỳ vọng lấy từ dữ liệu TOS giả (<see cref="SyncedPortFixture"/>).
/// </summary>
public sealed class DepartmentScopeTests(SyncedPortFixture fixture) : IClassFixture<SyncedPortFixture>
{
    private DvpApiFactory Factory => fixture.Factory;

    /// <summary>Tên và mã của các phòng khác xuất hiện ở đâu trong response (đã giải mã JSON).</summary>
    private static List<string> ForeignDepartmentMentions(JsonNode dashboard, string ownCode)
    {
        var strings = Json.AllStrings(dashboard).ToList();
        var hits = new List<string>();
        foreach (var (code, name) in Demo.Departments.Where(d => d.Key != ownCode))
        {
            if (strings.Any(s => s.Contains(name, StringComparison.Ordinal))) hits.Add(name);
            if (strings.Any(s => Regex.IsMatch(s, $@"\b{code}\b"))) hits.Add(code);
        }
        return hits;
    }

    public static TheoryData<string> Periods => new()
    {
        "periodType=month&year=2026&index=11&compare=plan",
        "periodType=quarter&year=2026&index=4&compare=yoy",
        "periodType=year&year=2026",
    };

    [Theory]
    [MemberData(nameof(Periods))]
    public async Task Own_scope_workforce_returns_scope_and_no_numbers(string period)
    {
        using var session = new ApiSession(Factory);
        await session.LoginAsync(Demo.KyThuat, fixture.DemoPassword);

        var dashboard = await session.GetObjectAsync($"/api/dashboard/workforce?{period}");

        Assert.Equal("KTVT", (string?)dashboard["scope"]?["departmentCode"]);
        Assert.Equal("Kỹ thuật – Vật tư", (string?)dashboard["scope"]?["departmentName"]);
        Assert.Empty(Json.KpiCodes(dashboard));
        Assert.Empty(Json.ReportIds(dashboard));
        Assert.Empty(Json.Alerts(dashboard));
        Assert.Empty(ForeignDepartmentMentions(dashboard, "KTVT"));
        // Không lọt số lao động toàn cảng vào bất cứ đâu trong response.
        Assert.DoesNotContain(Json.AllNumbers(dashboard), n => n is SyncedPortFixture.Nov2026Headcount or SyncedPortFixture.Nov2025Headcount);
    }

    [Fact]
    public async Task Own_scope_overview_has_no_workforce_kpi_and_names_no_other_department()
    {
        using var session = new ApiSession(Factory);
        await session.LoginAsync(Demo.KyThuat, fixture.DemoPassword);

        var overview = await session.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}");

        Assert.Null(overview["scope"]);
        Assert.DoesNotContain("teu_per_worker", Json.KpiCodes(overview));
        Assert.DoesNotContain("headcount", Json.KpiCodes(overview));
        Assert.DoesNotContain(Json.Alerts(overview), a => (string?)a["tab"] == "workforce");
        Assert.Empty(ForeignDepartmentMentions(overview, "KTVT"));
    }

    [Theory]
    [InlineData(Demo.NhanSu)]
    [InlineData(Demo.Bgd)]
    public async Task All_scope_sees_port_wide_headcount(string userName)
    {
        using var session = new ApiSession(Factory);
        await session.LoginAsync(userName, fixture.DemoPassword);

        var dashboard = await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");

        Assert.Null(dashboard["scope"]);
        Assert.Equal(["headcount", "teu_per_worker"], Json.KpiCodes(dashboard));
        Assert.Equal(["wf_productivity", "wf_headcount"], Json.ReportIds(dashboard));
        var headcount = Json.Kpi(dashboard, "headcount");
        Assert.Equal(SyncedPortFixture.Nov2026Headcount, (double?)headcount["value"]);
        Assert.Equal(SyncedPortFixture.Nov2025Headcount, (double?)headcount["previous"]);
        Assert.Equal(SyncedPortFixture.Nov2026Teu / SyncedPortFixture.Nov2026Headcount,
            (double)Json.Kpi(dashboard, "teu_per_worker")["value"]!, 1);
    }

    /// <summary>Quý 4/2026 lũy kế tới 30/11: bình quân 2 tháng đã có (10, 11), không kéo tháng 12 chưa tới vào thành 0 người.</summary>
    [Fact]
    public async Task Partial_quarter_headcount_averages_only_months_up_to_the_last_synced_day()
    {
        using var session = new ApiSession(Factory);
        await session.LoginAsync(Demo.Bgd, fixture.DemoPassword);

        var q4 = await session.GetObjectAsync("/api/dashboard/workforce?periodType=quarter&year=2026&index=4");

        Assert.Equal("2026-11-30", (string?)q4["period"]!["end"]);
        Assert.Equal((250 + SyncedPortFixture.Nov2026Headcount) / 2.0, (double?)Json.Kpi(q4, "headcount")["value"]);
    }

    /// <summary>
    /// Lớp dữ liệu, độc lập với lớp ẩn KPI và báo cáo ở trên: phạm vi "own" không nạp dòng chấm công nào, và có nạp nhầm thì
    /// PortMetrics vẫn không trả số. Mỗi lớp được kiểm riêng để bỏ 1 lớp là test đỏ.
    /// </summary>
    [Theory]
    [InlineData(Permissions.HrScopeOwn, "KTVT")]
    [InlineData("finance.fn_revenue.view", "KTVT")]
    public async Task Viewer_without_all_scope_never_loads_or_computes_staff_numbers(string permission, string department)
    {
        var facts = Factory.Services.GetRequiredService<SyncedFactSource>();
        var dashboards = Factory.Services.GetRequiredService<DashboardService>();
        var nov = new Slice(DateRange.OfMonth(2026, 11), Basis.Recording);
        var window = new DateRange(new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31));
        var limited = AccessScope.Of([permission], department);
        var all = AccessScope.Of([Permissions.HrScopeAll], null);

        var own = await PortSnapshot.LoadAsync(facts, window, dashboards.DataStart, dashboards.ReportingEnd, PortFactKinds.All, limited, default);
        Assert.Empty(own.Staff);
        var full = await PortSnapshot.LoadAsync(facts, window, dashboards.DataStart, dashboards.ReportingEnd, PortFactKinds.All, all, default);
        Assert.NotEmpty(full.Staff); // đối chứng: cùng dữ liệu, phạm vi toàn cảng thì có

        // Snapshot đủ chấm công mà người xem chỉ có phạm vi hạn chế: vẫn không tính ra số.
        Assert.Null(new PortMetrics(full, limited).Value("headcount", nov));
        Assert.Null(new PortMetrics(full, limited).Value("teu_per_worker", nov));
        Assert.Equal(SyncedPortFixture.Nov2026Headcount, new PortMetrics(full, all).Value("headcount", nov));
    }

    [Fact]
    public async Task Same_url_never_serves_another_viewers_response()
    {
        const string url = $"/api/dashboard/workforce?{Demo.Nov2026}";
        using var kyThuat = new ApiSession(Factory);
        using var nhanSu = new ApiSession(Factory);
        using var anonymous = new ApiSession(Factory);
        await kyThuat.LoginAsync(Demo.KyThuat, fixture.DemoPassword);
        await nhanSu.LoginAsync(Demo.NhanSu, fixture.DemoPassword);

        async Task CheckAsync(ApiSession session)
        {
            using var response = await session.GetAsync(url);
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            if (session == anonymous)
            {
                await Expect.Problem(response, HttpStatusCode.Unauthorized, "unauthenticated");
                return;
            }
            await Expect.Status(response, HttpStatusCode.OK);
            var body = await Json.ReadObjectAsync(response);
            if (session == kyThuat)
            {
                Assert.Equal("KTVT", (string?)body["scope"]?["departmentCode"]);
                Assert.Empty(Json.KpiCodes(body));
            }
            else
            {
                Assert.Null(body["scope"]);
                Assert.Equal(SyncedPortFixture.Nov2026Headcount, (double?)Json.Kpi(body, "headcount")["value"]);
            }
        }

        // Tuần tự xen kẽ, rồi đồng thời: response của người này không bao giờ đến tay người kia.
        foreach (var session in new[] { anonymous, kyThuat, nhanSu, anonymous, nhanSu, kyThuat, anonymous })
            await CheckAsync(session);
        await Task.WhenAll(Enumerable.Range(0, 24).Select(i => CheckAsync((i % 3) switch { 0 => kyThuat, 1 => nhanSu, _ => anonymous })));
    }
}
