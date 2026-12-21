using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Sync;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Tests.Infrastructure;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Đồng bộ TOS tự động cứ N giờ một lần (contract v1.11 mục 12.5). Vòng kiểm gọi tay bằng <see cref="SyncScheduler.TickAsync"/> trên đồng hồ
/// giả, không chờ giờ thật; vòng nền tắt bằng cấu hình trong mọi test.
/// </summary>
public sealed class SyncScheduleTests
{
    [Fact]
    public async Task Schedule_api_needs_data_sync_validates_and_writes_the_audit_log()
    {
        await using var factory = new ScheduledSyncFactory();

        using (var anonymous = new ApiSession(factory))
        {
            using var get = await anonymous.GetAsync("/api/sync/schedule");
            await Expect.Problem(get, HttpStatusCode.Unauthorized, "unauthenticated");
        }
        using (var bgd = new ApiSession(factory))
        {
            await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
            using var get = await bgd.GetAsync("/api/sync/schedule");
            await Expect.Problem(get, HttpStatusCode.Forbidden, "forbidden");
            using var put = await bgd.PutAsync("/api/sync/schedule", new { enabled = true, intervalHours = 2 });
            await Expect.Problem(put, HttpStatusCode.Forbidden, "forbidden");
        }

        using var admin = await AdminAsync(factory);
        var initial = await admin.GetObjectAsync("/api/sync/schedule");
        Assert.False((bool)initial["enabled"]!);
        Assert.Equal(2, (int)initial["intervalHours"]!);
        Assert.Null((int?)initial["lookbackDays"]);
        Assert.Null((string?)initial["nextRunAt"]);
        Assert.Null((string?)initial["lastRunAt"]);
        Assert.Null((string?)initial["updatedBy"]);
        Assert.Null((string?)initial["updatedAt"]);

        foreach (var hours in new[] { 0, 5, 25, -1 })
        {
            using var bad = await admin.PutAsync("/api/sync/schedule", new { enabled = true, intervalHours = hours });
            await Expect.ValidationError(bad, "intervalHours");
        }
        using (var noEnabled = await admin.PutAsync("/api/sync/schedule", new { intervalHours = 2 }))
            await Expect.ValidationError(noEnabled, "enabled");
        using (var noHours = await admin.PutAsync("/api/sync/schedule", new { enabled = false }))
            await Expect.ValidationError(noHours, "intervalHours");
        Assert.False((bool)(await admin.GetObjectAsync("/api/sync/schedule"))["enabled"]!);

        var saved = await PutAsync(admin, enabled: true, hours: 4);
        Assert.True((bool)saved["enabled"]!);
        Assert.Equal(4, (int)saved["intervalHours"]!);
        Assert.Equal(Demo.Admin, (string?)saved["updatedBy"]);
        Assert.Equal(Iso(factory.Clock.GetUtcNow()), (string?)saved["updatedAt"]);
        // Chưa chạy lần nào: chạy ở lần kiểm kế tiếp (trong vòng 1 phút).
        Assert.Null((string?)saved["lastRunAt"]);
        Assert.Equal(Iso(factory.Clock.GetUtcNow().AddMinutes(1)), (string?)saved["nextRunAt"]);
        // Gửi lại đúng cấu hình cũ vẫn 200 và vẫn ghi nhật ký.
        await PutAsync(admin, enabled: true, hours: 4);
        var off = await PutAsync(admin, enabled: false, hours: 4);
        Assert.Null((string?)off["nextRunAt"]);

        var audit = Json.Objects((await admin.GetObjectAsync("/api/admin/audit?action=sync.schedule"))["items"]).ToList();
        Assert.Equal(new string?[] { "Tắt, lấy lại từ đầu tháng trước", "Bật, mỗi 4 giờ, lấy lại từ đầu tháng trước", "Bật, mỗi 4 giờ, lấy lại từ đầu tháng trước" },
            audit.Select(a => (string?)a["detail"]));
        Assert.All(audit, a => Assert.Equal(Demo.Admin, (string?)a["userName"]));
    }

    [Fact]
    public async Task Due_run_goes_through_the_normal_sync_with_auto_as_requester()
    {
        await using var factory = new ScheduledSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var scheduler = SchedulerOf(factory);

        // Đang tắt (mặc định): không chạy.
        Assert.Equal(SchedulerTick.Disabled, await scheduler.TickAsync(CancellationToken.None));
        Assert.Empty(await RunsAsync(factory));

        using (var admin = await AdminAsync(factory))
            await PutAsync(admin, enabled: true, hours: 2);
        var start = factory.Clock.GetUtcNow();
        Assert.Equal(SchedulerTick.Succeeded, await scheduler.TickAsync(CancellationToken.None));
        var first = Assert.Single(await RunsAsync(factory));
        Assert.Equal(SchedulerTick.NotDue, await scheduler.TickAsync(CancellationToken.None));
        Assert.Equal(SyncScheduler.AutoUser, first.RequestedBy);
        Assert.Equal(SyncRun.Succeeded, first.Status);
        Assert.Equal(start.UtcDateTime, first.StartedAtUtc);
        // Khoảng mặc định như bấm tay không gửi from/to: chưa có lần thành công nào thì từ TosRules.FirstSyncFrom tới hôm nay.
        Assert.Equal(TosRules.FirstSyncFrom, first.From);
        Assert.Equal(TosRules.TodayInVietnam(factory.Clock), first.To);

        factory.Clock.Advance(TimeSpan.FromHours(2) - TimeSpan.FromMinutes(1));
        Assert.Equal(SchedulerTick.NotDue, await scheduler.TickAsync(CancellationToken.None));
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SchedulerTick.Succeeded, await scheduler.TickAsync(CancellationToken.None));
        var runs = await RunsAsync(factory);
        Assert.Equal(2, runs.Count);
        // Lần sau lấy lại từ đầu tháng trước tháng của ngày cuối đã đồng bộ, đúng như bấm tay.
        Assert.Equal(TosRules.MonthOf(first.To).AddMonths(-1), runs[1].From);

        using var later = await AdminAsync(factory);
        var history = Json.Objects((await later.GetObjectAsync("/api/sync/runs"))["items"]).ToList();
        Assert.All(history, r => Assert.Equal("auto", (string?)r["requestedBy"]));
        var audit = Json.Objects((await later.GetObjectAsync("/api/admin/audit?action=sync.tos"))["items"]).ToList();
        Assert.Equal(2, audit.Count);
        Assert.All(audit, a =>
        {
            Assert.Equal("auto", (string?)a["userName"]);
            Assert.Null((string?)a["ip"]);
        });
        var schedule = await later.GetObjectAsync("/api/sync/schedule");
        Assert.Equal(Iso(factory.Clock.GetUtcNow()), (string?)schedule["lastRunAt"]);
        Assert.Equal(Iso(factory.Clock.GetUtcNow().AddHours(2)), (string?)schedule["nextRunAt"]);
    }

    [Theory]
    [InlineData(null, null, "2024-12-01")]   // chưa đồng bộ lần nào
    [InlineData("2026-12-18", null, "2026-11-01")] // mặc định: đầu tháng trước
    [InlineData("2026-12-01", null, "2026-11-01")]
    [InlineData("2026-12-18", 7, "2026-12-11")]  // lùi 7 ngày từ hôm nay
    [InlineData("2026-12-18", 1, "2026-12-17")]
    [InlineData("2026-12-08", 3, "2026-12-08")]  // 10 ngày không đồng bộ, lùi 3: lấy nối từ ngày cuối đã có, không để hở
    [InlineData("2026-12-15", 3, "2026-12-15")]
    [InlineData("2026-12-16", 3, "2026-12-15")]
    [InlineData("2024-12-10", null, "2024-12-01")] // (v1.14) đầu tháng trước rơi trước 01/12/2024: lấy 01/12/2024, không tự gây 400
    public void Default_from_follows_the_lookback_days_without_leaving_a_gap(string? lastTo, int? lookbackDays, string expected)
    {
        var today = new DateOnly(2026, 12, 18);
        DateOnly? last = lastTo is null ? null : DateOnly.Parse(lastTo, CultureInfo.InvariantCulture);
        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), SyncScheduleRules.DefaultFrom(last, lookbackDays, today));
    }

    [Fact]
    public async Task Lookback_days_is_validated_saved_and_used_by_manual_and_auto_runs()
    {
        await using var factory = new ScheduledSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var today = TosRules.TodayInVietnam(factory.Clock);

        using (var admin = await AdminAsync(factory))
        {
            foreach (var days in new[] { 0, 2, 100, -7 })
            {
                using var bad = await admin.PutAsync("/api/sync/schedule", new { enabled = true, intervalHours = 2, lookbackDays = days });
                await Expect.ValidationError(bad, "lookbackDays");
            }
            using (var first = await admin.PostAsync("/api/sync/tos", new { }))
                await Expect.Status(first, HttpStatusCode.OK);

            using var put = await admin.PutAsync("/api/sync/schedule", new { enabled = true, intervalHours = 2, lookbackDays = 7 });
            await Expect.Status(put, HttpStatusCode.OK);
            Assert.Equal(7, (int?)(await Json.ReadObjectAsync(put))["lookbackDays"]);
            Assert.Equal(7, (int?)(await admin.GetObjectAsync("/api/sync/schedule"))["lookbackDays"]);

            using (var manual = await admin.PostAsync("/api/sync/tos", new { }))
                await Expect.Status(manual, HttpStatusCode.OK);
            var audit = Json.Objects((await admin.GetObjectAsync("/api/admin/audit?action=sync.schedule"))["items"]).ToList();
            Assert.Equal("Bật, mỗi 2 giờ, lấy lại 7 ngày", (string?)audit[0]["detail"]);
        }

        factory.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(SchedulerTick.Succeeded, await SchedulerOf(factory).TickAsync(CancellationToken.None));

        var runs = await RunsAsync(factory);
        Assert.Equal(TosRules.FirstSyncFrom, runs[0].From);
        Assert.Equal(today.AddDays(-7), runs[1].From);
        Assert.Equal(SyncScheduler.AutoUser, runs[2].RequestedBy);
        Assert.Equal(TosRules.TodayInVietnam(factory.Clock).AddDays(-7), runs[2].From);

        // Bỏ trống: về lại "từ đầu tháng trước".
        using var again = await AdminAsync(factory);
        using var reset = await again.PutAsync("/api/sync/schedule", new { enabled = false, intervalHours = 2 });
        await Expect.Status(reset, HttpStatusCode.OK);
        Assert.Null((int?)(await Json.ReadObjectAsync(reset))["lookbackDays"]);
    }

    [Fact]
    public async Task Manual_sync_at_10_with_a_2_hour_schedule_does_not_auto_run_before_12()
    {
        await using var factory = new ScheduledSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var scheduler = SchedulerOf(factory);
        var tenOClock = factory.Clock.GetUtcNow();

        using (var admin = await AdminAsync(factory))
        {
            await PutAsync(admin, enabled: true, hours: 2);
            using var manual = await admin.PostAsync("/api/sync/tos", new { });
            await Expect.Status(manual, HttpStatusCode.OK);
            var schedule = await admin.GetObjectAsync("/api/sync/schedule");
            Assert.Equal(Iso(tenOClock), (string?)schedule["lastRunAt"]);
            Assert.Equal(Iso(tenOClock.AddHours(2)), (string?)schedule["nextRunAt"]);
        }

        Assert.Equal(SchedulerTick.NotDue, await scheduler.TickAsync(CancellationToken.None));
        factory.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromMinutes(59));
        Assert.Equal(SchedulerTick.NotDue, await scheduler.TickAsync(CancellationToken.None));
        Assert.Equal(new[] { Demo.Admin }, (await RunsAsync(factory)).Select(r => r.RequestedBy));

        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SchedulerTick.Succeeded, await scheduler.TickAsync(CancellationToken.None));
        Assert.Equal(new[] { Demo.Admin, SyncScheduler.AutoUser }, (await RunsAsync(factory)).Select(r => r.RequestedBy));
    }

    [Fact]
    public async Task Failed_run_is_not_retried_before_the_interval_ends()
    {
        await using var factory = new ScheduledSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        factory.Tos.FailVesselsWith = new InvalidOperationException("TOS giả lỗi");
        var scheduler = SchedulerOf(factory);
        using (var admin = await AdminAsync(factory))
            await PutAsync(admin, enabled: true, hours: 1);

        Assert.Equal(SchedulerTick.Failed, await scheduler.TickAsync(CancellationToken.None));
        Assert.Equal(SyncRun.Failed, Assert.Single(await RunsAsync(factory)).Status);

        // Lỗi vẫn tính là một lần chạy: phút sau, và cả trước khi hết 1 giờ, không đọc lại TOS.
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SchedulerTick.NotDue, await scheduler.TickAsync(CancellationToken.None));
        factory.Clock.Advance(TimeSpan.FromMinutes(58));
        Assert.Equal(SchedulerTick.NotDue, await scheduler.TickAsync(CancellationToken.None));
        Assert.Single(await RunsAsync(factory));

        factory.Tos.FailVesselsWith = null;
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SchedulerTick.Succeeded, await scheduler.TickAsync(CancellationToken.None));
        Assert.Equal(new[] { SyncRun.Failed, SyncRun.Succeeded }, (await RunsAsync(factory)).Select(r => r.Status));
    }

    [Fact]
    public async Task Due_tick_while_another_sync_is_running_is_skipped()
    {
        await using var factory = new ScheduledSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var scheduler = SchedulerOf(factory);
        using var admin = await AdminAsync(factory);
        await PutAsync(admin, enabled: true, hours: 1);
        factory.Tos.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var running = admin.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" });
        await factory.Tos.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        // Lần đang chạy đã có dòng lịch sử: chờ hết khoảng để lịch đến hạn trong khi lần đó vẫn giữ khoá.
        factory.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(SchedulerTick.Busy, await scheduler.TickAsync(CancellationToken.None));

        factory.Tos.Gate.SetResult();
        using (var done = await running)
            await Expect.Status(done, HttpStatusCode.OK);
        // Lần bị bỏ qua không để lại dòng lịch sử nào; phút sau kiểm lại và chạy được.
        Assert.Single(await RunsAsync(factory));
        factory.Tos.Gate = null;
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SchedulerTick.Succeeded, await scheduler.TickAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Run_is_skipped_when_the_schedule_is_no_longer_due_once_the_lock_is_held()
    {
        // Hai máy chủ cùng DB: máy sau lấy được khoá khi máy trước đã chạy xong. Điều kiện kiểm lại trong khoá chặn lần chạy thứ hai.
        await using var factory = new ScheduledSyncFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new RunTosSyncCommand(null, new AdminActor("", SyncScheduler.AutoUser, null))
        {
            StillDue = _ => Task.FromResult(false),
        });

        Assert.Equal(StatusCodes.Status409Conflict, result.Error?.Status);
        Assert.Empty(await RunsAsync(factory));
    }

    [Fact]
    public async Task Tick_does_not_throw_when_the_schedule_cannot_be_read()
    {
        await using var factory = new ScheduledSyncFactory();
        var scheduler = SchedulerOf(factory);
        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<PortDbContext>>();
        await using (var db = await dbFactory.CreateDbContextAsync())
            await db.Database.ExecuteSqlRawAsync("DROP TABLE port.SyncSchedule");

        // Không đọc được lịch: coi như tắt ở phút này, không ném, không chạy.
        Assert.Equal(SchedulerTick.Error, await scheduler.TickAsync(CancellationToken.None));
        Assert.Equal(SchedulerTick.Error, await scheduler.TickAsync(CancellationToken.None));
        Assert.Empty(await RunsAsync(factory));
    }

    private static SyncScheduler SchedulerOf(ScheduledSyncFactory factory) => factory.Services.GetRequiredService<SyncScheduler>();

    /// <summary>Phiên mới mỗi lần: đồng hồ giả tiến vài giờ làm cookie 60 phút của phiên cũ hết hạn.</summary>
    private static async Task<ApiSession> AdminAsync(ScheduledSyncFactory factory)
    {
        var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        return admin;
    }

    private static async Task<JsonObject> PutAsync(ApiSession admin, bool enabled, int hours)
    {
        using var response = await admin.PutAsync("/api/sync/schedule", new { enabled, intervalHours = hours });
        await Expect.Status(response, HttpStatusCode.OK);
        return await Json.ReadObjectAsync(response);
    }

    private static async Task<List<SyncRun>> RunsAsync(ScheduledSyncFactory factory)
    {
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<PortDbContext>>().CreateDbContextAsync();
        return await db.SyncRuns.OrderBy(r => r.Id).ToListAsync();
    }

    private static string Iso(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
