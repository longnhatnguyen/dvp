using System.Globalization;
using System.Net;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// API trên TOS giả đã đồng bộ 01/10/2025–30/11/2026, dùng chung cho các test quyền xem và cảnh báo (contract v1.6 mục 8).
/// Số dựng sẵn để tháng 11/2026 có đủ 2 loại cảnh báo ngưỡng:
/// <list type="bullet">
/// <item>Tỷ lệ rỗng 40% (60/150 TEU) &gt; 27%: nghiêm trọng.</item>
/// <item>Chiếm dụng cầu bến 75% (9 chuyến × 120 giờ trên 2 cầu × 720 giờ): cảnh báo (70–80%).</item>
/// </list>
/// Lao động 11/2025: 240, 10/2026: 250, 11/2026: 260 người. Doanh thu 11/2025: 2,5 tỷ, 11/2026: 3 tỷ.
/// </summary>
public sealed class SyncedPortFixture : IAsyncLifetime
{
    public const int Nov2026Headcount = 260;
    public const int Nov2025Headcount = 240;
    public const double Nov2026Teu = 150;

    public TosSyncFactory Factory { get; } = new();

    public string DemoPassword => Factory.DemoPassword;

    public async Task InitializeAsync()
    {
        var tos = Factory.Tos;
        // 9 chuyến, mỗi chuyến nằm cầu đúng 120 giờ (5 ngày): BERTH1 5 chuyến liền nhau từ 01/11, BERTH2 4 chuyến.
        var start = new DateTime(2026, 11, 1);
        for (var i = 0; i < 9; i++)
        {
            var berth = i < 5 ? "BERTH1" : "BERTH2";
            var berthed = start.AddDays(5 * (i < 5 ? i : i - 5));
            var key = $"SHIP{i}2026";
            tos.Move(Day(berthed), key, "DS", "2", 10)
                .Ship(key, atd: Time(berthed.AddHours(120)), berthed: Time(berthed), ata: Time(berthed.AddHours(-2)), berth: berth);
        }
        tos.Move("2026-11-02", "SHIP02026", "LD", "2", 60, fullEmpty: "E")
            .Workers("2025-11", Nov2025Headcount)
            .Workers("2026-10", 250)
            .Workers("2026-11", Nov2026Headcount)
            .Invoice("2025-11-15", 2_500_000_000m)
            .Invoice("2026-11-15", 3_000_000_000m)
            .Trucks("2026-11-03", 10, 300m)
            .Dwelled("2026-11-03", 4, 20m);

        using var admin = new ApiSession(Factory);
        await admin.LoginAsync(Demo.Admin, Factory.DemoPassword);
        using var sync = await admin.PostAsync("/api/sync/tos", new { from = "2025-10-01", to = "2026-11-30" });
        await Expect.Status(sync, HttpStatusCode.OK);
    }

    public async Task DisposeAsync() => await Factory.DisposeAsync();

    private static string Day(DateTime t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Time(DateTime t) => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
