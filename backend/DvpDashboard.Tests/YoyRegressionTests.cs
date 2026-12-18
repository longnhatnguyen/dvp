using System.Net;
using DvpDashboard.Api.Data;
using DvpDashboard.Api.Data.Tos;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc #12, hồi quy V2: so cùng kỳ tháng 2/2025 phải gồm cả ngày 29/02/2024. Từ v1.14 chỉ đồng bộ được từ 01/12/2024: số năm
/// 2024 trước đó là số đã đồng bộ trước v1.14, test ghi thẳng vào DB (<see cref="SeedLegacyAsync"/>) rồi đồng bộ phần từ 01/12/2024.
/// </summary>
public sealed class YoyRegressionTests
{
    /// <summary>
    /// Chốt chặn chính của V2. Phải chạy trên số lọc theo NGÀY: sản lượng gom theo tháng ghi nhận (ngày đầu tháng) nên không bao giờ
    /// rơi mất 29/02, có làm hỏng <c>DateRange.ShiftYears</c> thì test sản lượng vẫn xanh. Doanh thu TOS lọc theo ngày hoá đơn:
    /// lùi T2/2025 thành 01–28/02/2024 là mất hoá đơn ngày 29/02.
    /// Đã kiểm bằng mutation: đổi ShiftYears thành <c>new(Start.AddYears(years), End.AddYears(years))</c> thì test này đỏ.
    /// </summary>
    [Fact]
    public async Task February_2025_yoy_previous_includes_29_february_2024_on_a_day_filtered_kpi()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Invoice("2024-02-10", 1_000_000)
            .Invoice("2024-02-29", 234_000)
            .Invoice("2024-03-01", 9_000_000) // ngay sau kỳ: lùi kỳ lệch sang 01/03 cũng phải bị bắt
            .Invoice("2025-02-12", 500_000);
        await SeedLegacyAsync(factory, _ => { });
        await SyncAsync(factory, "2024-12-01", "2025-02-28");

        using var viewer = new ApiSession(factory);
        await viewer.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var feb2025 = await viewer.GetObjectAsync("/api/dashboard/finance?periodType=month&year=2025&index=2&compare=yoy");
        var feb2024 = await viewer.GetObjectAsync("/api/dashboard/finance?periodType=month&year=2024&index=2");

        Assert.Equal(1_234_000, (double?)Json.Kpi(feb2024, "revenue")["value"]);
        Assert.Equal(1_234_000, (double?)Json.Kpi(feb2025, "revenue")["previous"]);
        Assert.Equal(500_000, (double?)Json.Kpi(feb2025, "revenue")["value"]);
    }

    /// <summary>Số TOS: so cùng kỳ T2/2025 lấy đúng số đã đồng bộ của T2/2024 (gom theo kỳ ghi nhận của chuyến).</summary>
    [Fact]
    public async Task February_2025_yoy_previous_reads_the_synced_numbers_of_february_2024()
    {
        await using var factory = new TosSyncFactory();
        factory.Tos
            .Move("2025-02-12", "FEB25A", "DS", "2", 40)
            .Ship("FEB25A", atd: "2025-02-13 06:00");
        await SeedLegacyAsync(factory, db => db.ContainerDaily.AddRange(
            Legacy("2024-02-10", "FEB24A", "DS", "1", "2", boxes: 100, teu: 100),
            Legacy("2024-02-29", "FEB24B", "LD", "3", "4", boxes: 7, teu: 14)));
        await SyncAsync(factory, "2024-12-01", "2025-02-28");

        using var viewer = new ApiSession(factory);
        await viewer.LoginAsync(Demo.Bgd, factory.DemoPassword);
        var feb2025 = await viewer.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2025&index=2&compare=yoy");
        // compare=plan vẫn nhận (contract v1.6): xử lý như so cùng kỳ.
        var feb2024 = await viewer.GetObjectAsync("/api/dashboard/throughput?periodType=month&year=2024&index=2&compare=plan");

        var previous = (double?)Json.Kpi(feb2025, "teu")["previous"];
        var actual2024 = (double?)Json.Kpi(feb2024, "teu")["value"];
        Assert.Equal("yoy", (string?)feb2024["compare"]);
        Assert.Equal(114, actual2024);
        Assert.Equal(actual2024, previous);
        Assert.Equal(40, (double?)Json.Kpi(feb2025, "teu")["value"]);
    }

    /// <summary>Lần đồng bộ thành công 01/01–30/11/2024 (trước v1.14) cùng số nó đã gom: độ phủ cho tháng 2/2024 và tháng liền trước.</summary>
    private static async Task SeedLegacyAsync(TosSyncFactory factory, Action<PortDbContext> addFacts)
    {
        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<PortDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync();
        var finished = DateTime.UtcNow.AddDays(-1);
        db.SyncRuns.Add(new SyncRun
        {
            StartedAtUtc = finished.AddMinutes(-1), FinishedAtUtc = finished, From = new DateOnly(2024, 1, 1), To = new DateOnly(2024, 11, 30),
            Status = SyncRun.Succeeded, RequestedBy = "legacy",
        });
        addFacts(db);
        await db.SaveChangesAsync();
    }

    private static ContainerDaily Legacy(string day, string shipKey, string jobType, string cargoClass, string size, int boxes, int teu)
    {
        var date = DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture);
        return new ContainerDaily
        {
            WorkDate = date, WorkMonth = new DateOnly(date.Year, date.Month, 1), ShipKey = shipKey, Operator = "MSC", JobType = jobType,
            CargoClass = cargoClass, FullEmpty = "F", Size = size, Boxes = boxes, Teu = teu,
        };
    }

    private static async Task SyncAsync(TosSyncFactory factory, string from, string to)
    {
        using var admin = new ApiSession(factory);
        await admin.LoginAsync(Demo.Admin, factory.DemoPassword);
        using var sync = await admin.PostAsync("/api/sync/tos", new { from, to });
        await Expect.Status(sync, HttpStatusCode.OK);
    }
}
