using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>429 rate_limited có retryAfterSeconds và header Retry-After cùng giá trị (contract v1.1 mục 1, 5).</summary>
public sealed class RateLimitTests(StrictRateLimitFactory factory) : IClassFixture<StrictRateLimitFactory>
{
    [Fact]
    public async Task Too_many_logins_from_one_ip_return_429_with_retry_after()
    {
        using var noisy = new ApiSession(factory, clientIp: "10.0.0.1");
        for (var attempt = 1; attempt <= StrictRateLimitFactory.Limit; attempt++)
        {
            using var allowed = await noisy.PostLoginAsync("khong.co.ai", "sai-mat-khau");
            await Expect.Problem(allowed, HttpStatusCode.Unauthorized, "invalid_credentials");
        }

        using var rejected = await noisy.PostLoginAsync(Demo.Bgd, factory.DemoPassword);

        var problem = await Expect.Problem(rejected, HttpStatusCode.TooManyRequests, "rate_limited");
        var seconds = Expect.RetryAfterSeconds(problem);
        Assert.InRange(seconds, 1, 60);
        Assert.True(rejected.Headers.TryGetValues("Retry-After", out var header), "429 phải có header Retry-After.");
        Assert.Equal(seconds.ToString(System.Globalization.CultureInfo.InvariantCulture), Assert.Single(header));
        Assert.Null(noisy.Cookie("dvp.auth"));

        // Hạn mức tính theo IP: máy khác vẫn đăng nhập được.
        using var other = new ApiSession(factory, clientIp: "10.0.0.2");
        await other.LoginAsync(Demo.Bgd, factory.DemoPassword);
    }
}
