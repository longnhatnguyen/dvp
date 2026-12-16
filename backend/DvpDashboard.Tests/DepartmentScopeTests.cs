using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DvpDashboard.Api.Data;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #4 (lọc phòng), #5 (xem toàn bộ), #6 (hồi quy A1: không lộ response giữa người dùng).
/// Số kỳ vọng tính thẳng từ data source, không qua lớp tính KPI của API.
/// </summary>
public sealed class DepartmentScopeTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private IPortDataSource Data => factory.Services.GetRequiredService<IPortDataSource>();

    private List<WorkforceMonth> Rows(DateOnly start, DateOnly end, string? department) =>
        Data.Workforce.Where(w => w.Month >= start && w.Month <= end && (department is null || w.DepartmentCode == department)).ToList();

    /// <summary>"Số lao động bình quân các tháng trong kỳ".</summary>
    private double ExpectedHeadcount(DateOnly start, DateOnly end, string? department) =>
        Rows(start, end, department).GroupBy(w => w.Month).Average(g => g.Sum(w => (double)w.Headcount));

    private double ExpectedPayroll(DateOnly start, DateOnly end, string? department) =>
        Rows(start, end, department).Sum(w => w.TotalPay);

    private static (DateOnly Start, DateOnly End) RangeOf(JsonObject dashboard) =>
        (DateOnly.Parse((string)dashboard["period"]!["start"]!), DateOnly.Parse((string)dashboard["period"]!["end"]!));

    private static void AssertClose(double expected, double? actual, string what)
    {
        Assert.True(actual is not null, $"{what}: không có giá trị");
        Assert.True(Math.Abs(expected - actual!.Value) <= Math.Max(0.01, Math.Abs(expected) * 1e-9),
            $"{what}: mong đợi {expected}, nhận {actual}");
    }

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

    public static TheoryData<string, string> Periods => new()
    {
        { "periodType=month&year=2026&index=11", "plan" },
        { "periodType=quarter&year=2026&index=3", "yoy" },
        { "periodType=year&year=2025", "plan" },
    };

    [Theory]
    [MemberData(nameof(Periods))]
    public async Task Own_scope_workforce_contains_only_own_department(string period, string compare)
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KyThuat, factory.DemoPassword);

        var dashboard = await session.GetObjectAsync($"/api/dashboard/workforce?{period}&compare={compare}");
        var (start, end) = RangeOf(dashboard);

        Assert.Equal("KTVT", (string?)dashboard["scope"]?["departmentCode"]);
        Assert.Equal("Kỹ thuật – Vật tư", (string?)dashboard["scope"]?["departmentName"]);
        AssertClose(ExpectedHeadcount(start, end, "KTVT"), (double?)Json.Kpi(dashboard, "headcount")["value"], "headcount KTVT");
        AssertClose(ExpectedPayroll(start, end, "KTVT"), (double?)Json.Kpi(dashboard, "payroll")["value"], "payroll KTVT");
        Assert.DoesNotContain("payroll_per_teu", Json.KpiCodes(dashboard));
        Assert.DoesNotContain("teu_per_worker", Json.KpiCodes(dashboard));
        Assert.Equal(["wf_structure"], Json.ReportIds(dashboard));
        Assert.All(Json.Objects(dashboard["kpis"]), k => Assert.Null((double?)k["target"]));
        Assert.Empty(ForeignDepartmentMentions(dashboard, "KTVT"));

        if (compare == "yoy")
        {
            // previous (so cùng kỳ) cũng tính trên dữ liệu phòng mình.
            AssertClose(ExpectedHeadcount(start.AddYears(-1), end.AddYears(-1), "KTVT"),
                (double?)Json.Kpi(dashboard, "headcount")["previous"], "headcount KTVT cùng kỳ");
        }
    }

    [Fact]
    public async Task Own_scope_monthly_payroll_structure_sums_to_own_department()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KyThuat, factory.DemoPassword);

        var dashboard = await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
        var structure = Json.Objects(dashboard["reports"]).Single(r => (string?)r["id"] == "wf_structure");

        // Cột tháng 11 (chỉ số 10) của biểu đồ cơ cấu quỹ lương = quỹ lương tháng 11/2026 của KTVT.
        var november = Json.Objects(structure["series"]).Sum(s => (double?)s["data"]![10] ?? 0);
        var month = new DateOnly(2026, 11, 1);
        AssertClose(ExpectedPayroll(month, month, "KTVT"), november, "cơ cấu quỹ lương T11 KTVT");
    }

    [Fact]
    public async Task Own_scope_overview_payroll_is_own_department_and_names_no_other()
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.KyThuat, factory.DemoPassword);

        var overview = await session.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}");
        var (start, end) = RangeOf(overview);

        Assert.Equal("KTVT", (string?)overview["scope"]?["departmentCode"]);
        AssertClose(ExpectedPayroll(start, end, "KTVT"), (double?)Json.Kpi(overview, "payroll")["value"], "payroll KTVT ở overview");
        Assert.Null((double?)Json.Kpi(overview, "payroll")["target"]);
        Assert.Empty(ForeignDepartmentMentions(overview, "KTVT"));
    }

    [Theory]
    [InlineData(Demo.NhanSu)]
    [InlineData(Demo.Bgd)]
    public async Task All_scope_sees_all_eight_departments(string userName)
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(userName, factory.DemoPassword);

        var dashboard = await session.GetObjectAsync($"/api/dashboard/workforce?{Demo.Nov2026}");
        var (start, end) = RangeOf(dashboard);
        var byDepartment = Json.Objects(dashboard["reports"]).Single(r => (string?)r["id"] == "wf_dept");

        Assert.Null(dashboard["scope"]);
        Assert.Equal("Lao động và quỹ lương theo phòng/đội", (string?)byDepartment["title"]);
        Assert.Equal(Demo.Departments.Values.Order(),Json.Strings(byDepartment["categories"]).Order());
        AssertClose(ExpectedHeadcount(start, end, null), (double?)Json.Kpi(dashboard, "headcount")["value"], "headcount toàn cảng");
        // Đối chứng cho bộ quét chuỗi ở test "own": ở đây nó phải thấy đủ 7 phòng còn lại.
        Assert.Equal(7, ForeignDepartmentMentions(dashboard, "KTVT").Count(m => Demo.Departments.Values.Contains(m)));
    }

    [Fact]
    public async Task Same_url_never_serves_another_viewers_response()
    {
        const string url = $"/api/dashboard/workforce?{Demo.Nov2026}";
        using var kyThuat = new ApiSession(factory);
        using var nhanSu = new ApiSession(factory);
        using var anonymous = new ApiSession(factory);
        await kyThuat.LoginAsync(Demo.KyThuat, factory.DemoPassword);
        await nhanSu.LoginAsync(Demo.NhanSu, factory.DemoPassword);
        var month = new DateOnly(2026, 11, 1);
        var ownHeadcount = ExpectedHeadcount(month, month, "KTVT");
        var allHeadcount = ExpectedHeadcount(month, month, null);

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
            var headcount = (double?)Json.Kpi(body, "headcount")["value"];
            if (session == kyThuat)
            {
                Assert.Equal("KTVT", (string?)body["scope"]?["departmentCode"]);
                AssertClose(ownHeadcount, headcount, "headcount của tp.kythuat");
            }
            else
            {
                Assert.Null(body["scope"]);
                AssertClose(allHeadcount, headcount, "headcount của nhansu");
            }
        }

        // Tuần tự xen kẽ, rồi đồng thời: response của người này không bao giờ đến tay người kia.
        foreach (var session in new[] { anonymous, kyThuat, nhanSu, anonymous, nhanSu, kyThuat, anonymous })
            await CheckAsync(session);
        await Task.WhenAll(Enumerable.Range(0, 24).Select(i => CheckAsync((i % 3) switch { 0 => kyThuat, 1 => nhanSu, _ => anonymous })));
    }
}
