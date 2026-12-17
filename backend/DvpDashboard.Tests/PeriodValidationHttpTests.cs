using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Contract mục 8, bước 5: tham số kỳ sai qua HTTP trả 400 validation với errors.&lt;field&gt; của đúng 1 trường, không phải 500.
/// Handler không tự kiểm lại tham số kỳ, nên thiếu PeriodValidationBehavior trong pipeline thì các ca này ra 500.
/// </summary>
public sealed class PeriodValidationHttpTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    public static TheoryData<string, string, string> InvalidPeriods => new()
    {
        { "throughput", "periodType=realtime", "periodType" },
        { "throughput", "periodType=shift", "periodType" },
        { "roro", "periodType=Week", "periodType" },
        { "overview", "periodType=Month&year=2026&index=11", "periodType" }, // phân biệt hoa thường
        { "operations", "periodType=month&year=1999&index=1", "year" },    // ngoài miền dữ liệu
        { "workforce", "periodType=year&year=2099", "year" },
        { "finance", "year=abc", "year" },                                 // sai kiểu
        { "throughput", "periodType=month&year=2026&index=13", "index" },
        { "throughput", "periodType=quarter&year=2025&index=5", "index" },
        { "overview", "periodType=month&year=2026&index=0", "index" },
        { "operations", "periodType=month&year=2026&index=x", "index" },
        { "finance", "compare=budget", "compare" },
        { "workforce", "periodType=week&year=abc&compare=bad", "compare" }, // compare kiểm trước, chỉ báo 1 trường
    };

    [Theory]
    [MemberData(nameof(InvalidPeriods))]
    public async Task Invalid_period_returns_400_for_one_field(string tab, string query, string field)
    {
        using var session = new ApiSession(factory);
        await session.LoginAsync(Demo.Bgd, factory.DemoPassword);

        using var response = await session.GetAsync($"/api/dashboard/{tab}?{query}");

        var problem = await Expect.ValidationError(response, field);
        Assert.Single(problem["errors"]!.AsObject());
    }
}
