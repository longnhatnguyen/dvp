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

    /// <summary>Có giá trị thì lần đọc container chờ tới khi gate mở.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Báo khi một lần đồng bộ đã bắt đầu đọc TOS (tức đang giữ khoá).</summary>
    public TaskCompletionSource Entered { get; private set; } = NewSignal();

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

    public void ResetEntered() => Entered = NewSignal();

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Thêm 1 nhóm container đã xong ở cầu tàu.</summary>
    public FakeTosSource Move(string day, string shipKey, string jobType, string size, int boxes, string fullEmpty = "F", string op = "MSC")
    {
        Containers.Add(new TosContainerGroup(DateOnly.Parse(day, CultureInfo.InvariantCulture), shipKey, op, jobType, jobType == "LD" ? "3" : "1", fullEmpty, size, boxes));
        return this;
    }

    public FakeTosSource Ship(string shipKey, string? atd, string? lastWork = null)
    {
        Vessels.Add(new TosVessel(shipKey, shipKey[..4], "2026", "0001", "MSC", "BERTH1", null, null,
            atd is null ? null : DateTime.Parse(atd, CultureInfo.InvariantCulture),
            lastWork is null ? null : DateTime.Parse(lastWork, CultureInfo.InvariantCulture)));
        return this;
    }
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
