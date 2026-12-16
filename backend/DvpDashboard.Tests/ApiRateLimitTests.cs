using System.Globalization;
using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>429 theo người dùng cho /api/dashboard/* và /api/meta (contract mục 1, RateLimit:ApiPerMinute).</summary>
public sealed class ApiRateLimitTests(StrictApiRateLimitFactory factory) : IClassFixture<StrictApiRateLimitFactory>
{
    [Fact]
    public async Task Too_many_dashboard_calls_by_one_user_return_429_without_affecting_others()
    {
        // Cùng IP (TestServer), khác người dùng: hạn mức phải tính theo người dùng.
        using var heavy = new ApiSession(factory);
        using var other = new ApiSession(factory);
        await heavy.LoginAsync(Demo.Bgd, factory.DemoPassword);
        await other.LoginAsync(Demo.NhanSu, factory.DemoPassword);

        for (var i = 0; i < StrictApiRateLimitFactory.Limit; i++)
            await heavy.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}");

        using var rejected = await heavy.GetAsync($"/api/dashboard/overview?{Demo.Nov2026}");
        var problem = await Expect.Problem(rejected, HttpStatusCode.TooManyRequests, "rate_limited");
        var seconds = Expect.RetryAfterSeconds(problem);
        Assert.InRange(seconds, 1, 60);
        Assert.True(rejected.Headers.TryGetValues("Retry-After", out var header), "429 phải có header Retry-After.");
        Assert.Equal(seconds.ToString(CultureInfo.InvariantCulture), Assert.Single(header));

        await other.GetObjectAsync($"/api/dashboard/overview?{Demo.Nov2026}");
        await other.GetObjectAsync("/api/meta");
    }
}
