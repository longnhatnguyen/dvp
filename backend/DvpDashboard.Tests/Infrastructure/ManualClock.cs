using DvpDashboard.Api.Data.Tos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// Đồng hồ giả: chỉ đổi khi test gọi <see cref="Advance"/>. Repo chưa có gói Microsoft.Extensions.TimeProvider.Testing (FakeTimeProvider)
/// và không cài thêm gói, nên tự viết phần cần dùng: giờ hiện tại. Timer vẫn chạy theo giờ thật (không test nào dùng timer của đồng hồ này).
/// </summary>
public sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    private long _ticks = start.UtcTicks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

    public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);

    /// <summary>
    /// 6 giờ trước giờ thật, bỏ giây lẻ. Lùi lại để test tiến đồng hồ vài giờ vẫn không vượt giờ thật: nhật ký (lọc mặc định 7 ngày tới hôm nay
    /// theo giờ thật) vẫn thấy mọi dòng, kể cả khi test chạy sát nửa đêm.
    /// </summary>
    public static ManualClock BeforeNow()
    {
        var at = DateTimeOffset.UtcNow.AddHours(-6);
        return new ManualClock(new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0, TimeSpan.Zero));
    }
}

/// <summary>API với TOS giả và đồng hồ giả, cho test lịch đồng bộ tự động (contract v1.11 mục 12.5).</summary>
public sealed class ScheduledSyncFactory : DvpApiFactory
{
    public FakeTosSource Tos { get; } = new();
    public ManualClock Clock { get; } = ManualClock.BeforeNow();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ITosSource>(Tos);
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}
