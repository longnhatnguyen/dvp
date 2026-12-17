using System.Globalization;
using DvpDashboard.Api.Data.Tos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// TOS giả trong bộ nhớ. Test không bao giờ gọi TOS thật. Dữ liệu sửa được giữa 2 lần đồng bộ (giả lập TOS sửa số);
/// <see cref="Gate"/> giữ lần đọc đầu tiên lại để test chạy song song.
/// </summary>
public sealed class FakeTosSource : ITosSource
{
    private readonly Lock _lock = new();

    public List<TosContainerGroup> Containers { get; } = [];
    public List<TosRoroGroup> Roro { get; } = [];
    public List<TosVessel> Vessels { get; } = [];
    public List<TosGateDay> Gates { get; } = [];
    public List<TosDwellDay> Dwell { get; } = [];
    public List<TosRevenueDay> Revenue { get; } = [];
    public List<TosStaffMonth> Staff { get; } = [];

    /// <summary>Có giá trị thì lần đọc container chờ tới khi gate mở.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Báo khi một lần đồng bộ đã bắt đầu đọc TOS (tức đang giữ khoá).</summary>
    public TaskCompletionSource Entered { get; } = NewSignal();

    /// <summary>Có giá trị thì lần đọc chuyến tàu ném lỗi này (giả lập TOS lỗi sau khi đã đọc xong 2 bảng kia).</summary>
    public Exception? FailVesselsWith { get; set; }

    public async Task<IReadOnlyList<TosContainerGroup>> GetContainerMovesAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        Entered.TrySetResult();
        if (Gate is { } gate) await gate.Task.WaitAsync(ct);
        lock (_lock) return Containers.Where(c => c.WorkDate >= from && c.WorkDate <= to).ToList();
    }

    public Task<IReadOnlyList<TosRoroGroup>> GetRoroMovesAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        lock (_lock) return Task.FromResult<IReadOnlyList<TosRoroGroup>>(Roro.Where(r => r.WorkDate >= from && r.WorkDate <= to).ToList());
    }

    /// <summary>Như TOS thật: chỉ chuyến có tác nghiệp trong khoảng.</summary>
    public Task<IReadOnlyList<TosVessel>> GetVesselsAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (FailVesselsWith is { } error) throw error;
        lock (_lock)
        {
            var keys = Containers.Where(c => c.WorkDate >= from && c.WorkDate <= to).Select(c => c.ShipKey)
                .Concat(Roro.Where(r => r.WorkDate >= from && r.WorkDate <= to).Select(r => r.ShipKey))
                .ToHashSet();
            return Task.FromResult<IReadOnlyList<TosVessel>>(Vessels.Where(v => keys.Contains(v.ShipKey)).ToList());
        }
    }

    public Task<IReadOnlyList<TosGateDay>> GetGateDaysAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        lock (_lock) return Task.FromResult<IReadOnlyList<TosGateDay>>(Gates.Where(g => g.Day >= from && g.Day <= to).ToList());
    }

    public Task<IReadOnlyList<TosDwellDay>> GetDwellDaysAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        lock (_lock) return Task.FromResult<IReadOnlyList<TosDwellDay>>(Dwell.Where(d => d.Day >= from && d.Day <= to).ToList());
    }

    public Task<IReadOnlyList<TosRevenueDay>> GetRevenueDaysAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        lock (_lock) return Task.FromResult<IReadOnlyList<TosRevenueDay>>(Revenue.Where(r => r.Day >= from && r.Day <= to).ToList());
    }

    /// <summary>Như SQL thật: lọc theo ngày chấm công, gom về ngày đầu tháng.</summary>
    public Task<IReadOnlyList<TosStaffMonth>> GetStaffMonthsAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        lock (_lock)
            return Task.FromResult<IReadOnlyList<TosStaffMonth>>(Staff.Where(s => s.Month.AddMonths(1).AddDays(-1) >= from && s.Month <= to).ToList());
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Thêm 1 nhóm container đã xong ở cầu tàu.</summary>
    public FakeTosSource Move(string day, string shipKey, string jobType, string size, int boxes, string fullEmpty = "F", string op = "MSC")
    {
        Containers.Add(new TosContainerGroup(DateOnly.Parse(day, CultureInfo.InvariantCulture), shipKey, op, jobType, jobType == "LD" ? "3" : "1", fullEmpty, size, boxes));
        return this;
    }

    /// <summary>Thêm 1 chuyến. <paramref name="berthed"/>: giờ cập cầu; null thì chuyến không có số thời gian (bph, thời gian ở cảng).</summary>
    public FakeTosSource Ship(string shipKey, string? atd, string? lastWork = null, string? berthed = null, string? ata = null,
        string berth = "BERTH1", string op = "MSC")
    {
        Vessels.Add(new TosVessel(shipKey, shipKey[..4], "2026", "0001", op, berth, Time(ata), Time(berthed), Time(atd), Time(lastWork)));
        return this;
    }

    /// <summary>Lượt xe qua cổng của 1 ngày: số lượt và tổng phút.</summary>
    public FakeTosSource Trucks(string day, int trucks, decimal minutes)
    {
        Gates.Add(new TosGateDay(Day(day), trucks, minutes));
        return this;
    }

    /// <summary>Container rời bãi trong 1 ngày: số cont và tổng ngày lưu bãi.</summary>
    public FakeTosSource Dwelled(string day, int containers, decimal days)
    {
        Dwell.Add(new TosDwellDay(Day(day), containers, days));
        return this;
    }

    /// <summary>Doanh thu hoá đơn của 1 ngày, đồng.</summary>
    public FakeTosSource Invoice(string day, decimal amount, int invoices = 1)
    {
        Revenue.Add(new TosRevenueDay(Day(day), invoices, amount));
        return this;
    }

    /// <summary>Số lao động có chấm công trong tháng (<paramref name="month"/> dạng yyyy-MM).</summary>
    public FakeTosSource Workers(string month, int headcount)
    {
        Staff.Add(new TosStaffMonth(Day(month + "-01"), headcount));
        return this;
    }

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);

    private static DateTime? Time(string? value) => value is null ? null : DateTime.Parse(value, CultureInfo.InvariantCulture);
}

/// <summary>API dùng TOS giả. Mỗi instance 1 DB riêng như <see cref="DvpApiFactory"/>.</summary>
public sealed class TosSyncFactory : DvpApiFactory
{
    public FakeTosSource Tos { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services => services.AddSingleton<ITosSource>(Tos));
    }
}
