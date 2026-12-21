using System.Net;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Đồng bộ chép dòng thô (contract v1.14 mục 12.1 "Cách chép"): dòng TOS xoá trong khoảng, dòng sửa muộn ngoài khoảng, ATD nhập muộn,
/// lỗi giữa chừng, ShipKey khác hoa thường. TOS giả trả dòng thô như TOS thật; số kiểm qua API dashboard và bản chép trong DB.
/// </summary>
public sealed class TosRawSyncTests
{
    private const string Nov = "periodType=month&year=2026&index=11&compare=plan";
    private const string Dec = "periodType=month&year=2026&index=12&compare=plan";

    [Fact]
    public async Task Rows_deleted_or_edited_in_tos_inside_the_range_follow_tos()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        Assert.Equal(10, await TeuAsync(bgd, Nov));
        // Lần đầu chép từ 01/12/2024 dù khoảng xin bắt đầu 01/10/2026.
        Assert.Contains(factory.Tos.Reads, r => r.Table == TosRawTables.QuayJob && r.From == new DateTime(2024, 12, 1));

        factory.Tos.QuayJobs.RemoveRange(0, 3);
        // Sửa tại chỗ (cùng khoá, cùng ngày, update_time đứng yên): bước (a) so từng dòng nên vẫn ghi lại.
        factory.Tos.QuayJobs[0].IsoSztp = "42G1";
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        Assert.Equal(8, await TeuAsync(bgd, Nov));
        Assert.Equal(7, await RawCountAsync(factory, "QUAYJOB"));
    }

    [Fact]
    public async Task Tos_is_read_in_pages_of_5000_rows_by_key_without_losing_or_repeating_rows()
    {
        await using var factory = new TosSyncFactory();
        // 2 trang đầy + 1 dòng: 3 câu đọc khoảng (a) của QUAYJOB, câu sau bắt đầu sau khoá dòng cuối câu trước.
        var boxes = 2 * TosRawCopy.PageSize + 1;
        factory.Tos.Move("2026-11-10", "SHIPA2026", "DS", "2", boxes).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        Assert.Equal(boxes, await RawCountAsync(factory, "QUAYJOB"));
        Assert.Equal(boxes, await StoredTeuAsync(factory, "2026-11-10"));
        var pages = factory.Tos.Reads.Where(r => r.Table == TosRawTables.QuayJob && r.From is not null).ToList();
        Assert.Equal(3, pages.Count);
        Assert.All(pages, r => Assert.Equal(TosRawCopy.PageSize, r.Take));
        Assert.Null(pages[0].AfterKey);
        Assert.NotNull(pages[1].AfterKey);
        Assert.True(Comparer<object>.Default.Compare(pages[2].AfterKey!, pages[1].AfterKey!) > 0);
        // Mọi lần đọc TOS đều có giới hạn trang, kể cả bảng danh mục.
        Assert.All(factory.Tos.Reads, r => Assert.Equal(TosRawCopy.PageSize, r.Take));
    }

    [Fact]
    public async Task Late_edit_outside_the_range_recomputes_both_the_old_and_the_new_day()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00")
            .Trucks("2026-11-10", 2, 60m);
        var started = tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        Assert.Equal(10, await DayTeuAsync(bgd, "2026-11-10"));

        // TOS sửa sau lần đồng bộ: 4 cont chuyển sang 12/11, 1 cont sang ngày trước 12/2024 (ra khỏi bản chép), 1 lượt xe sang 13/11.
        // Một cont khác bị sửa sang 11/11 mà update_time đứng yên (sửa bằng đường khác): bước (b) không thấy được.
        var edited = started.AddHours(1);
        foreach (var row in tos.QuayJobs.Take(4)) (row.Fdate, row.UpdateTime) = (new DateTime(2026, 11, 12, 12, 0, 0), edited);
        (tos.QuayJobs[4].Fdate, tos.QuayJobs[4].UpdateTime) = (new DateTime(2024, 11, 30, 12, 0, 0), edited);
        tos.QuayJobs[5].Fdate = new DateTime(2026, 11, 11, 12, 0, 0);
        var truck = tos.Gates[0];
        (truck.TimeIn, truck.TimeOut, truck.UpdateTime) = (new DateTime(2026, 11, 13, 8, 0, 0), new DateTime(2026, 11, 13, 9, 0, 0), edited);
        tos.Now = started.AddHours(2);

        // Khoảng chỉ có 01/12: mọi thay đổi trên đều nằm ngoài khoảng.
        await SyncAsync(admin, "2026-12-01", "2026-12-01");
        Assert.Contains(tos.Reads, r => r.Table == TosRawTables.QuayJob && r.ChangedAfter == started - TosRawCopy.Overlap);
        Assert.Equal(5, await DayTeuAsync(bgd, "2026-11-10")); // 10 − 4 − 1; cont sửa "lặng lẽ" vẫn ở ngày cũ
        Assert.Equal(0, await DayTeuAsync(bgd, "2026-11-11"));
        Assert.Equal(4, await DayTeuAsync(bgd, "2026-11-12"));
        Assert.Equal(9, await RawCountAsync(factory, "QUAYJOB"));
        var operations = await bgd.GetObjectAsync("/api/dashboard/operations?periodType=day&date=2026-11-13");
        Assert.Equal(60, (double?)Json.Kpi(operations, "truck_turnaround")["value"]);

        // Lần chạy có khoảng chứa ngày đó thì bắt được cả dòng sửa lặng lẽ (giới hạn đã biết của contract v1.14).
        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Equal(4, await DayTeuAsync(bgd, "2026-11-10"));
        Assert.Equal(1, await DayTeuAsync(bgd, "2026-11-11"));
        Assert.Equal(9, await TeuAsync(bgd, Nov));
    }

    /// <summary>
    /// Review C1: lần chạy tay có <c>to</c> cũ (lấy lại 01/2025) sau khi TOS sửa muộn 1 cont của 10/11/2026. Bước (b) không được chặn trên
    /// theo <c>to</c>: chặn thì bản cũ bị xoá mà không ghi lại, 10/11 tính lại thiếu 1 cont mãi.
    /// </summary>
    [Fact]
    public async Task Manual_run_with_an_old_to_keeps_late_edits_of_later_days()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var started = tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        (tos.QuayJobs[0].OprId, tos.QuayJobs[0].UpdateTime) = ("CMA", started.AddHours(1));
        tos.Now = started.AddHours(2);
        await SyncAsync(admin, "2025-01-01", "2025-01-31");

        Assert.Equal(10, await DayTeuAsync(bgd, "2026-11-10"));
        Assert.Equal(10, await RawCountAsync(factory, "QUAYJOB"));
        Assert.Equal("CMA", await ScalarAsync(factory, $"SELECT OprID FROM tos.QUAYJOB WHERE ID = {tos.QuayJobs[0].Id};"));
    }

    /// <summary>
    /// Ngày dòng sửa muộn chạm mà sau <c>to</c> lớn nhất đã đồng bộ thì chưa dựng số (bản chép ngày đó chưa đủ, độ phủ chưa tới);
    /// dòng vẫn ở bản chép, lần chạy có khoảng chứa ngày đó dựng đủ.
    /// </summary>
    [Fact]
    public async Task Late_edit_to_a_day_after_every_synced_to_waits_for_the_run_that_covers_it()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 3).Move("2026-12-05", "SHIPB2026", "DS", "2", 2)
            .Ship("SHIPA2026", atd: "2026-11-12 08:00").Ship("SHIPB2026", atd: "2026-12-06 08:00");
        var started = tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        (tos.QuayJobs[0].Fdate, tos.QuayJobs[0].UpdateTime) = (new DateTime(2026, 12, 5, 12, 0, 0), started.AddHours(1));
        tos.Now = started.AddHours(2);
        await SyncAsync(admin, "2026-11-01", "2026-11-03");
        Assert.Equal(2, await StoredTeuAsync(factory, "2026-11-10"));
        Assert.Equal(0, await StoredTeuAsync(factory, "2026-12-05"));
        Assert.Equal(1, await RawCountAsync(factory, "QUAYJOB", "Fdate >= '2026-12-01'"));

        tos.Now = started.AddHours(3);
        await SyncAsync(admin, "2026-12-01", "2026-12-10");
        Assert.Equal(3, await StoredTeuAsync(factory, "2026-12-05"));
    }

    /// <summary>
    /// Review C2 (R6): DB đã đồng bộ bằng bản trước v1.14 tới 30/11/2026, lần v1.14 đầu là chạy tay với <c>to</c> cũ. Lần chép đầu phải
    /// chép tới ngày đã đồng bộ (30/11), không chỉ tới <c>to</c>: không thì sửa muộn 1 cont của 10/11 làm ngày đó dựng lại từ 1 dòng.
    /// </summary>
    [Fact]
    public async Task First_raw_copy_on_a_db_synced_before_v114_copies_through_the_last_synced_day()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var started = tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        await LegacySync.SeedAsync(factory, "2024-12-01", "2026-11-30",
            LegacySync.Containers("2026-11-10", "SHIPA2026", "DS", "1", "2", boxes: 10, teu: 10));
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2025-01-01", "2025-01-31");
        Assert.Contains(tos.Reads, r => r.Table == TosRawTables.QuayJob && r.From == new DateTime(2024, 12, 1) && r.ToExclusive == new DateTime(2026, 12, 1));

        (tos.QuayJobs[0].OprId, tos.QuayJobs[0].UpdateTime) = ("CMA", started.AddHours(1));
        tos.Now = started.AddHours(2);
        await SyncAsync(admin, "2026-12-01", "2026-12-01");

        Assert.Equal(10, await StoredTeuAsync(factory, "2026-11-10"));
        Assert.Equal(10, await DayTeuAsync(bgd, "2026-11-10"));
    }

    /// <summary>
    /// Review I5 (R4): chạy tay <c>from</c> sau ngày cuối đã chép (bỏ hở 01–09/12). Lần chép lấp luôn khoảng hở, nên sửa muộn 1 cont của
    /// 05/12 về sau dựng ngày đó từ bản chép đủ, không phải từ 1 dòng (số đó lọt vào TEU của danh sách chuyến dù màn chặn theo độ phủ).
    /// </summary>
    [Fact]
    public async Task Run_starting_after_a_gap_fills_the_raw_copy_of_the_gap()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 3).Ship("SHIPA2026", atd: "2026-11-11 08:00")
            .Move("2026-12-05", "SHIPG2026", "DS", "2", 10).Move("2026-12-12", "SHIPG2026", "DS", "2", 5)
            .Ship("SHIPG2026", atd: "2026-12-12 20:00");
        var started = tos.Now = new DateTime(2026, 12, 16, 9, 0, 0);
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        tos.Now = started.AddHours(1);
        await SyncAsync(admin, "2026-12-10", "2026-12-15");
        Assert.Equal(10, await RawCountAsync(factory, "QUAYJOB", "Fdate >= '2026-12-05' AND Fdate < '2026-12-06'"));

        var row = tos.QuayJobs.First(q => q.ShipKey == "SHIPG2026");
        (row.OprId, row.UpdateTime) = ("CMA", started.AddHours(2));
        tos.Now = started.AddHours(3);
        await SyncAsync(admin, "2026-12-16", "2026-12-16");

        Assert.Equal(10, await StoredTeuAsync(factory, "2026-12-05"));
    }

    /// <summary>
    /// Review I1: TOS chuyển 1 dòng ra khỏi khoảng ngay sau lần đọc khoảng (a), trước lần đọc phần đổi (b). Cùng khoá có ở cả 2 lần đọc;
    /// lấy bản (b), đọc sau. Trước đây ghi cả 2 bản: lỗi trùng khoá 2627, lần chạy 502.
    /// </summary>
    [Fact]
    public async Task Row_moved_between_the_window_read_and_the_change_read_takes_the_later_version()
    {
        await using var factory = new RacingTosFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 3).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var started = tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        tos.Now = started.AddHours(2);
        factory.Racer.AfterWindowRead = () =>
            (tos.QuayJobs[0].Fdate, tos.QuayJobs[0].UpdateTime) = (new DateTime(2026, 10, 5, 12, 0, 0), started.AddHours(2));
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        Assert.Null(factory.Racer.AfterWindowRead); // đã chạy đúng giữa 2 lần đọc
        Assert.Equal(2, await StoredTeuAsync(factory, "2026-11-10"));
        Assert.Equal(1, await StoredTeuAsync(factory, "2026-10-05"));
        Assert.Equal(3, await RawCountAsync(factory, "QUAYJOB"));
    }

    /// <summary>Chi tiết hàng RoRo đổi chuyến, dòng tác nghiệp của nó ngoài khoảng: ngày RoRo đó vẫn tính lại theo chuyến mới.</summary>
    [Fact]
    public async Task Roro_cargo_change_recomputes_the_roro_day_outside_the_range()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Roro.Add(new TosRoroGroup(new DateOnly(2026, 11, 10), "SHIPR2026", "MSC", "DS", "1", 3, 30m, 0m));
        tos.Ship("SHIPR2026", atd: "2026-11-12 08:00").Ship("SHIPS2026", atd: "2026-11-13 08:00");
        tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        Assert.Equal("SHIPR2026", await ScalarAsync(factory, "SELECT MAX(ShipKey) FROM port.RoroDaily WHERE WorkDate = '2026-11-10';"));

        tos.Roro[0] = tos.Roro[0] with { ShipKey = "SHIPS2026" };
        tos.Now = tos.Now.AddHours(2);
        await SyncAsync(admin, "2026-12-01", "2026-12-01");

        Assert.Equal("SHIPS2026", await ScalarAsync(factory, "SELECT MAX(ShipKey) FROM port.RoroDaily WHERE WorkDate = '2026-11-10';"));
    }

    /// <summary>Cont rời bãi sửa muộn sang ngày khác, ngoài khoảng: số lưu bãi của cả ngày cũ và ngày mới tính lại.</summary>
    [Fact]
    public async Task Late_edit_of_a_yard_stay_recomputes_the_dwell_of_both_days()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Dwelled("2026-11-10", 2, 6m);
        var started = tos.Now = new DateTime(2026, 12, 1, 9, 0, 0);
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        Assert.Equal(2, await StoredDwellAsync(factory, "2026-11-10"));

        var stay = tos.Dwell[0];
        (stay.DateOut, stay.UpdateTime) = (new DateTime(2026, 11, 12, 12, 0, 0), started.AddHours(1));
        tos.Now = started.AddHours(2);
        await SyncAsync(admin, "2026-12-01", "2026-12-01");

        Assert.Equal(1, await StoredDwellAsync(factory, "2026-11-10"));
        Assert.Equal(1, await StoredDwellAsync(factory, "2026-11-12"));
    }

    /// <summary>
    /// Dòng TOS chỉ đổi hoa thường (cột chuỗi của TOS không phân biệt hoa thường): bản chép vẫn ghi lại theo TOS, cả bảng tác nghiệp
    /// (so trong khoảng) lẫn lịch tàu (chép cả bảng).
    /// </summary>
    [Fact]
    public async Task Rows_changing_only_letter_case_are_written_again()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 1).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, _) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");
        Assert.Equal("SHIP", await ShipIdAsync(admin));

        tos.QuayJobs[0].OprId = "msc";
        tos.Vessels[0].ShipId = "Ship";
        await SyncAsync(admin, "2026-11-01", "2026-11-30");

        Assert.Equal("Ship", await ShipIdAsync(admin));
        Assert.Equal("msc", await ScalarAsync(factory, $"SELECT OprID FROM tos.QUAYJOB WHERE ID = {tos.QuayJobs[0].Id};"));
    }

    /// <summary>(v1.14) Bản chép thô là gương của TOS từ 01/12/2024: <c>from</c> sớm hơn bị từ chối trước khi đọc TOS.</summary>
    [Fact]
    public async Task From_before_december_2024_is_rejected()
    {
        await using var factory = new TosSyncFactory();
        var (admin, _) = await SessionsAsync(factory);
        using var response = await admin.PostAsync("/api/sync/tos", new { from = "2024-11-30", to = "2024-12-31" });
        var problem = await Expect.ValidationError(response, "from");
        Assert.Equal("Dữ liệu chỉ đồng bộ từ 01/12/2024.", (string?)problem["errors"]!["from"]![0]);
        // Chỉ gửi `to`: lỗi ở ô người dùng đã nhập (review I6).
        using var onlyTo = await admin.PostAsync("/api/sync/tos", new { to = "2024-11-15" });
        problem = await Expect.ValidationError(onlyTo, "to");
        Assert.Equal("Dữ liệu chỉ đồng bộ từ 01/12/2024.", (string?)problem["errors"]!["to"]![0]);
        Assert.False(factory.Tos.Entered.Task.IsCompleted);

        using var floor = await admin.PostAsync("/api/sync/tos", new { from = "2024-12-01", to = "2024-12-31" });
        await Expect.Status(floor, HttpStatusCode.OK);
    }

    /// <summary>
    /// Kịch bản F1 (review v1.13): chuyến làm hàng xong 30/11, chưa có ATD; TOS nhập ATD 01/12 sau lần đồng bộ. Lấy lại 1 ngày thì khoảng
    /// không còn chứa 30/11, nhưng dòng VESSEL_SCHEDULE đổi nên kỳ ghi nhận vẫn tính lại sang 12/2026. Kỳ sửa tay vẫn giữ.
    /// </summary>
    [Fact]
    public async Task Late_atd_moves_the_vessel_period_even_with_one_day_lookback()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-30", "SHIPF2026", "DS", "2", 10).Ship("SHIPF2026", atd: null)
            .Move("2026-11-29", "SHIPM2026", "DS", "2", 5).Ship("SHIPM2026", atd: null);
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-12-01");
        Assert.Equal(15, await TeuAsync(bgd, Nov));
        using (var put = await admin.PutAsync("/api/sync/vessels/SHIPM2026/period", new { period = "2026-10", reason = "Ghi về tháng 10" }))
            await Expect.Status(put, HttpStatusCode.OK);

        tos.Vessels.Single(v => v.ShipKey == "SHIPF2026").Atd = new DateTime(2026, 12, 1, 8, 0, 0);
        tos.Vessels.Single(v => v.ShipKey == "SHIPM2026").Atd = new DateTime(2026, 12, 2, 8, 0, 0);
        using (var schedule = await admin.PutAsync("/api/sync/schedule", new { enabled = false, intervalHours = 2, lookbackDays = 1 }))
            await Expect.Status(schedule, HttpStatusCode.OK);
        using (var response = await admin.PostAsync("/api/sync/tos", new { }))
        {
            await Expect.Status(response, HttpStatusCode.OK);
            var run = await Json.ReadObjectAsync(response);
            Assert.Equal("2026-12-01", (string?)run["from"]); // min(hôm nay − 1, ngày cuối đã đồng bộ): 30/11 ngoài khoảng
        }

        var december = Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-12"))["items"])
            .ToDictionary(v => (string)v["shipKey"]!);
        Assert.Equal("2026-12", (string?)december["SHIPF2026"]["period"]);
        Assert.Equal("2026-12", (string?)december["SHIPM2026"]["defaultPeriod"]);
        Assert.True((bool)december["SHIPM2026"]["isManual"]!);
        Assert.Equal("2026-10", (string?)december["SHIPM2026"]["period"]);
        Assert.Equal(10, await TeuAsync(bgd, Dec));
        Assert.Equal(0, await TeuAsync(bgd, Nov));
    }

    /// <summary>Lỗi khi đang ghi (TOS trả 2 dòng trùng khoá): rollback cả bản chép lẫn số tổng hợp; sửa xong chạy lại thì đủ.</summary>
    [Fact]
    public async Task Failure_while_writing_keeps_the_raw_copy_and_the_numbers()
    {
        await using var factory = new TosSyncFactory();
        var tos = factory.Tos;
        tos.Move("2026-11-10", "SHIPA2026", "DS", "2", 10).Ship("SHIPA2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        tos.Move("2026-11-11", "SHIPA2026", "DS", "2", 5);
        var duplicate = new FakeQuayJob { Id = tos.QuayJobs[0].Id, Fdate = new DateTime(2026, 11, 11, 13, 0, 0), ShipKey = "SHIPA2026", JobType = "DS" };
        tos.QuayJobs.Add(duplicate);
        using (var failed = await admin.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-30" }))
            await Expect.Problem(failed, HttpStatusCode.BadGateway, "sync_failed");
        var latest = Json.Objects((await admin.GetObjectAsync("/api/sync/runs"))["items"]).First();
        Assert.Equal("Lỗi SQL Server (mã 2627).", (string?)latest["error"]);
        Assert.Equal(10, await TeuAsync(bgd, Nov));
        Assert.Equal(10, await RawCountAsync(factory, "QUAYJOB"));

        tos.QuayJobs.Remove(duplicate);
        await SyncAsync(admin, "2026-11-01", "2026-11-30");
        Assert.Equal(15, await TeuAsync(bgd, Nov));
    }

    /// <summary>Collation của TOS: ShipKey khác hoa thường, có khoảng trắng cuối vẫn là 1 chuyến, nối được lịch tàu như trên TOS.</summary>
    [Fact]
    public async Task Ship_keys_differing_in_case_or_trailing_spaces_are_one_vessel()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos.Move("2026-11-10", "shipc2026 ", "DS", "2", 3).Move("2026-11-10", "SHIPC2026", "DS", "2", 2)
            .Move("2026-11-11", "ShipC2026", "LD", "4", 1)
            .Ship("ShipC2026", atd: "2026-11-12 08:00");
        var (admin, bgd) = await SessionsAsync(factory);
        await SyncAsync(admin, "2026-10-01", "2026-11-30");

        var vessel = Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single();
        Assert.Equal("SHIPC2026", (string?)vessel["shipKey"]);
        Assert.NotNull((string?)vessel["atd"]);
        var nov = await bgd.GetObjectAsync($"/api/dashboard/throughput?{Nov}");
        Assert.Equal(7, (double?)Json.Kpi(nov, "teu")["value"]);
        Assert.Equal(1, (double?)Json.Kpi(nov, "vessel_calls")["value"]);
    }

    /// <summary>Danh mục cột của bộ chép (<see cref="TosRawTables"/>) khớp bảng EF sinh migration: lệch là SqlBulkCopy hỏng ở lần chạy đầu.</summary>
    [Fact]
    public void Raw_table_catalog_matches_the_ef_model()
    {
        using var db = new PortDbContext(new DbContextOptionsBuilder<PortDbContext>().UseSqlServer("Server=.;Database=model-only").Options);
        foreach (var table in TosRawTables.All)
        {
            var entity = db.Model.GetEntityTypes().Single(e => e.GetTableName() == table.Name && e.GetSchema() == TosRawTables.Schema);
            Assert.Equal(table.Columns.Order(StringComparer.Ordinal), entity.GetProperties().Select(p => p.GetColumnName()).Order(StringComparer.Ordinal));
            Assert.Equal([table.Key], entity.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName()));
        }
    }

    private static async Task<(ApiSession Admin, ApiSession Bgd)> SessionsAsync(DvpApiFactory factory)
    {
        var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        var bgd = new ApiSession(factory); // admin không xem được màn số liệu
        await bgd.LoginAsync(Demo.Bgd, factory.DemoPassword);
        return (admin, bgd);
    }

    private static async Task SyncAsync(ApiSession session, string from, string to)
    {
        using var response = await session.PostAsync("/api/sync/tos", new { from, to });
        await Expect.Status(response, HttpStatusCode.OK);
        Assert.Equal("succeeded", (string?)(await Json.ReadObjectAsync(response))["status"]);
    }

    private static async Task<double?> TeuAsync(ApiSession session, string period) =>
        (double?)Json.Kpi(await session.GetObjectAsync($"/api/dashboard/throughput?{period}"), "teu")["value"];

    private static Task<double?> DayTeuAsync(ApiSession session, string day) => TeuAsync(session, $"periodType=day&date={day}");

    private static async Task<int> RawCountAsync(DvpApiFactory factory, string table, string where = "1 = 1") =>
        (int)(await ScalarAsync(factory, $"SELECT COUNT(*) FROM tos.[{table}] WHERE {where};"))!;

    /// <summary>Số đã gom trong DB, kể cả ngày màn dashboard chưa cho xem (chưa phủ đủ tháng trước).</summary>
    private static async Task<int> StoredTeuAsync(DvpApiFactory factory, string day) =>
        (int)(await ScalarAsync(factory, $"SELECT ISNULL(SUM(Teu), 0) FROM port.ContainerDaily WHERE WorkDate = '{day}';"))!;

    private static async Task<int> StoredDwellAsync(DvpApiFactory factory, string day) =>
        (int)(await ScalarAsync(factory, $"SELECT ISNULL(SUM(Containers), 0) FROM port.DwellDaily WHERE Day = '{day}';"))!;

    private static async Task<string?> ShipIdAsync(ApiSession admin) =>
        (string?)Json.Objects((await admin.GetObjectAsync("/api/sync/vessels?month=2026-11"))["items"]).Single()["shipId"];

    private static async Task<object?> ScalarAsync(DvpApiFactory factory, string sql)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString(factory.DatabaseName));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        // SQL là hằng trong test (tên bảng, ngày, khoá số do TOS giả sinh).
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }
}

/// <summary>TOS giả chạy 1 hành động ngay sau lần đọc khoảng (a) của QUAYJOB, trước lần đọc phần đổi (b): TOS sửa dòng giữa 2 lần đọc.</summary>
public sealed class RacingTosSource(FakeTosSource inner) : ITosSource
{
    public Action? AfterWindowRead { get; set; }

    public Task<DateTime> NowAsync(CancellationToken ct) => inner.NowAsync(ct);

    public async Task<TosRows> ReadAsync(TosRawQuery query, CancellationToken ct)
    {
        var rows = await inner.ReadAsync(query, ct);
        if (query.Table == TosRawTables.QuayJob && query.From is not null && AfterWindowRead is { } action)
        {
            AfterWindowRead = null;
            action();
        }
        return rows;
    }
}

public sealed class RacingTosFactory : DvpApiFactory
{
    public RacingTosFactory() => Racer = new RacingTosSource(Tos);

    public FakeTosSource Tos { get; } = new();
    public RacingTosSource Racer { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services => services.AddFakeTos(Tos).AddSingleton<ITosSource>(Racer));
    }
}
