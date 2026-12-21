using System.Data;
using System.Globalization;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// TOS giả trong bộ nhớ, trả dòng thô như <see cref="SqlTosSource"/> (contract v1.14): cùng tên cột, lọc theo ngày nghiệp vụ hoặc
/// <c>update_time</c>, không gom nhóm. Test không bao giờ gọi TOS thật. Dữ liệu sửa được giữa 2 lần đồng bộ (giả lập TOS sửa, xoá dòng);
/// <see cref="Gate"/> giữ lần đọc đầu tiên lại để test chạy song song.
/// </summary>
public sealed class FakeTosSource : ITosSource
{
    /// <summary><c>update_time</c> mặc định của dòng giả: rất cũ, nên dòng chỉ được chép khi nằm trong khoảng đồng bộ (bước a).</summary>
    public static readonly DateTime OldUpdateTime = new(2000, 1, 1);

    private readonly Lock _lock = new();
    private decimal _nextId = 1;

    /// <summary>Dòng QUAYJOB. <see cref="Move"/> thêm mỗi container 1 dòng.</summary>
    public List<FakeQuayJob> QuayJobs { get; } = [];

    /// <summary>Nhóm RoRo; mỗi nhóm nở ra <see cref="TosRoroGroup.Units"/> dòng RORO_QUAYJOB và chi tiết hàng khi đọc.</summary>
    public List<TosRoroGroup> Roro { get; } = [];

    public List<FakeSchedule> Vessels { get; } = [];
    public List<FakeGateMove> Gates { get; } = [];
    public List<FakeYardStay> Dwell { get; } = [];

    /// <summary>(v1.19) Khối bãi (bảng BLOCK).</summary>
    public List<FakeBlock> Blocks { get; } = [];

    /// <summary>
    /// (v1.28) Dòng thô của 5 danh mục chỉ chép về (VESSELS, RORO_BLOCK, RORO_MNF_LD, CARGO_TYPE, EQUIPMENTS), đúng thứ tự
    /// <see cref="TosRawTable.Columns"/>. Bảng không có ở đây: trống.
    /// </summary>
    public Dictionary<TosRawTable, List<object?[]>> RawCatalogs { get; } = [];

    /// <summary>(v1.19) Hãng xe, giờ vào/ra bãi cho mọi xe của 1 nhóm RoRo (chi tiết hàng). Nhóm không có ở đây: các cột này null.</summary>
    public Dictionary<TosRoroGroup, FakeRoroCargoInfo> RoroInfo { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Số doanh thu đã có trong DB từ trước v1.14 (thôi đồng bộ): ghi thẳng vào DB lúc API khởi động (<see cref="LegacyFactSeeder"/>).</summary>
    public List<RevenueDaily> Revenue { get; } = [];

    /// <summary>Số lao động đã có trong DB từ trước v1.14 (thôi đồng bộ), như <see cref="Revenue"/>.</summary>
    public List<StaffMonthly> Staff { get; } = [];

    /// <summary>Giờ hiện tại của TOS (giờ Việt Nam). Test dòng sửa muộn đặt giờ này và <c>update_time</c> của dòng.</summary>
    public DateTime Now { get; set; } = DateTime.UtcNow + TosRules.VietnamOffset;

    /// <summary>Có giá trị thì lần đọc đầu tiên của 1 lần đồng bộ chờ tới khi gate mở.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Báo khi một lần đồng bộ đã bắt đầu đọc TOS (tức đang giữ khoá).</summary>
    public TaskCompletionSource Entered { get; } = NewSignal();

    /// <summary>Có giá trị thì lần đọc VESSEL_SCHEDULE ném lỗi này (giả lập TOS lỗi sau khi đã đọc xong các bảng tác nghiệp).</summary>
    public Exception? FailVesselsWith { get; set; }

    /// <summary>Các lần đọc bảng, theo thứ tự.</summary>
    public List<TosRawQuery> Reads { get; } = [];

    public async Task<DateTime> NowAsync(CancellationToken ct)
    {
        Entered.TrySetResult();
        if (Gate is { } gate) await gate.Task.WaitAsync(ct);
        lock (_lock) return Now;
    }

    public Task<TosRows> ReadAsync(TosRawQuery query, CancellationToken ct)
    {
        var table = query.Table;
        if (table == TosRawTables.VesselSchedule && FailVesselsWith is { } error) throw error;
        DataTable data;
        lock (_lock)
        {
            Reads.Add(query);
            data = NewTable(table);
            var rows = RowsOf(table).Where(r => Matches(table, query, r));
            if (query.Take is { } take)
            {
                // Như TOS thật: TOP (take) … WHERE khoá > AfterKey ORDER BY khoá.
                var key = IndexOf(table, table.Key);
                rows = rows.Where(r => query.AfterKey is null || Comparer<object>.Default.Compare(r[key]!, query.AfterKey) > 0)
                    .OrderBy(r => r[key], Comparer<object?>.Default).Take(take);
            }
            foreach (var row in rows) data.Rows.Add(row);
        }
        return Task.FromResult(new TosRows(data.CreateDataReader()));
    }

    private static bool Matches(TosRawTable table, TosRawQuery query, object?[] row)
    {
        var column = (string name) => row[IndexOf(table, name)] as DateTime?;
        if (query.Open && column(table.BusinessDate!) is not null) return false;
        if (query.From is { } from && !(column(table.BusinessDate!) >= from)) return false;
        if (query.ToExclusive is { } to && !(column(table.BusinessDate!) < to)) return false;
        if (query.ChangedAfter is { } after && !(column(TosRawTables.UpdateTime) > after)) return false;
        return true;
    }

    private IEnumerable<object?[]> RowsOf(TosRawTable table)
    {
        if (table == TosRawTables.QuayJob)
            return QuayJobs.Select(q => new object?[]
            {
                q.Id, q.Fdate, q.ShipKey, q.OprId, q.JobType, q.CntrClass, q.Status, q.IsoSztp, q.JobStatus, q.UpdateTime, q.DMethod, q.StartDate,
                q.CntrNo, q.CargoType, q.CMaLoaiPt1, q.DMethodOut,
            });
        if (table == TosRawTables.GateMonitor)
            return Gates.Select(g => new object?[]
            {
                g.RowGuid, g.TimeIn, g.TimeOut, g.UpdateTime, g.TruckNo, g.CntrNo, g.CJMode, g.Block, g.Bay, g.Row, g.Tier, g.Equipment,
            });
        if (table == TosRawTables.CntrDetails)
            return Dwell.Select(c => new object?[]
            {
                c.Id, c.DateIn, c.DateOut, c.UpdateTime, c.CntrNo, c.IsoSztp, c.CargoType, c.OprId, c.Status, c.Block,
                c.CmStatus, c.LocalSzpt, c.CjMode,
            });
        if (table == TosRawTables.VesselSchedule)
            return Vessels.Select(v => new object?[]
            {
                v.ShipKey, v.ShipId, v.ShipYear, v.ShipVoy, v.Operator, v.Berth, v.Ata, v.BerthDate, v.Atd, v.UpdateTime, v.DisQty, v.LoadQty, v.Etc,
            });
        if (table == TosRawTables.RoroQuayJob)
            return RoroRows().Select(r => new object?[] { r.Job, r.Fdate, r.Master, r.Group.JobType, "C", OldUpdateTime });
        if (table == TosRawTables.RoroCargo)
            return RoroRows().Where(r => r.Cargo is not null).Select(r => new object?[]
            {
                r.Cargo, r.Group.ShipKey, r.Group.Operator, r.Group.CargoClass, r.Weight, OldUpdateTime,
                RoroInfo.GetValueOrDefault(r.Group)?.Maker, RoroInfo.GetValueOrDefault(r.Group)?.DateIn, RoroInfo.GetValueOrDefault(r.Group)?.DateOut,
                RoroInfo.GetValueOrDefault(r.Group)?.CmStatus, RoroInfo.GetValueOrDefault(r.Group)?.Block,
            });
        if (table == TosRawTables.Block)
            return Blocks.Select(b => new object?[] { b.RowGuid, b.Name, b.Capacity, b.RfPlugs, b.IsVirtual, b.UpdateTime });
        if (TosRawTables.Catalogs.Contains(table))
            return RawCatalogs.GetValueOrDefault(table) ?? [];
        throw new ArgumentOutOfRangeException(nameof(table), table.Name, null);
    }

    /// <summary>
    /// Nở nhóm RoRo ra từng xe. Khoá sinh theo vị trí nhóm và số thứ tự xe (ổn định giữa các lần đọc). Khối lượng: phần kg dồn vào xe đầu
    /// (phải vượt ngưỡng), phần tấn chia mỗi xe tối đa 100 tấn, để cộng từng dòng theo <see cref="TosRules.RoroTonnes(decimal?)"/> ra đúng 2 phần
    /// của nhóm. Nhóm không có chuyến, hãng, loại hàng là xe không nối được chi tiết hàng.
    /// </summary>
    private IEnumerable<(Guid Job, DateTime Fdate, string Master, Guid? Cargo, decimal Weight, TosRoroGroup Group)> RoroRows()
    {
        for (var g = 0; g < Roro.Count; g++)
        {
            var group = Roro[g];
            var unjoined = group is { ShipKey: "", Operator: "", CargoClass: "" };
            var weights = new decimal[group.Units];
            var first = 0;
            if (group.KgPart > 0)
            {
                if (group.KgPart <= TosRules.RoroKgThreshold) throw new InvalidOperationException("Phần kg phải lớn hơn ngưỡng.");
                weights[0] = group.KgPart;
                first = 1;
            }
            var tonnes = group.TonnesPart;
            for (var i = first; i < weights.Length && tonnes > 0; i++) tonnes -= weights[i] = Math.Min(tonnes, TosRules.RoroKgThreshold);
            if (tonnes > 0) throw new InvalidOperationException("Không đủ xe để chia phần tấn.");
            for (var u = 0; u < group.Units; u++)
            {
                var cargo = Id(g, u, 2);
                yield return (Id(g, u, 1), group.WorkDate.ToDateTime(new TimeOnly(12, 0)),
                    (unjoined ? Id(g, u, 3) : cargo).ToString(), unjoined ? null : cargo, weights[u], group);
            }
        }
    }

    private static Guid Id(int group, int unit, byte kind)
    {
        var bytes = new byte[16];
        BitConverter.GetBytes(group).CopyTo(bytes, 0);
        BitConverter.GetBytes(unit).CopyTo(bytes, 4);
        bytes[8] = kind;
        return new Guid(bytes);
    }

    private static DataTable NewTable(TosRawTable table)
    {
        var data = new DataTable(table.Name);
        foreach (var column in table.Columns) data.Columns.Add(column, typeof(object));
        return data;
    }

    private static int IndexOf(TosRawTable table, string column) => table.Columns.ToList().IndexOf(column);

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Thêm <paramref name="boxes"/> container đã xong ở cầu tàu (mỗi container 1 dòng QUAYJOB, 12:00 của ngày).</summary>
    public FakeTosSource Move(string day, string shipKey, string jobType, string size, int boxes, string fullEmpty = "F", string op = "MSC")
    {
        for (var i = 0; i < boxes; i++)
            QuayJobs.Add(new FakeQuayJob
            {
                Id = _nextId++, Fdate = Day(day).ToDateTime(new TimeOnly(12, 0)), ShipKey = shipKey, OprId = op, JobType = jobType,
                CntrClass = jobType == "LD" ? "3" : "1", Status = fullEmpty, IsoSztp = size.Length == 0 ? null : size + "2G1",
            });
        return this;
    }

    /// <summary>
    /// Thêm 1 chuyến vào lịch tàu. <paramref name="berthed"/>: giờ cập cầu; null thì chuyến không có số thời gian (bph, thời gian ở cảng).
    /// <paramref name="lastWork"/> không còn dùng (v1.14): tác nghiệp cuối tính ở local từ dòng tác nghiệp.
    /// </summary>
    public FakeTosSource Ship(string shipKey, string? atd, string? lastWork = null, string? berthed = null, string? ata = null,
        string berth = "BERTH1", string op = "MSC")
    {
        _ = lastWork;
        Vessels.Add(new FakeSchedule
        {
            ShipKey = shipKey, ShipId = shipKey[..4], ShipYear = "2026", ShipVoy = "0001", Operator = op, Berth = berth,
            Ata = Time(ata), BerthDate = Time(berthed), Atd = Time(atd),
        });
        return this;
    }

    /// <summary>Lượt xe qua cổng của 1 ngày: số lượt và tổng phút (chia đều theo giây, phần lẻ vào lượt đầu).</summary>
    public FakeTosSource Trucks(string day, int trucks, decimal minutes)
    {
        var start = Day(day).ToDateTime(new TimeOnly(8, 0));
        foreach (var seconds in Split((long)(minutes * 60), trucks))
            Gates.Add(new FakeGateMove { RowGuid = Guid.NewGuid(), TimeIn = start, TimeOut = start.AddSeconds(seconds) });
        return this;
    }

    /// <summary>Container rời bãi trong 1 ngày (12:00): số cont và tổng ngày lưu bãi (chia đều theo giây).</summary>
    public FakeTosSource Dwelled(string day, int containers, decimal days)
    {
        var dateOut = Day(day).ToDateTime(new TimeOnly(12, 0));
        foreach (var seconds in Split((long)(days * 86400), containers))
            Dwell.Add(new FakeYardStay { Id = _nextId++, DateIn = dateOut.AddSeconds(-seconds), DateOut = dateOut });
        return this;
    }

    /// <summary>Doanh thu hoá đơn của 1 ngày, đồng: số đã có trong DB, không qua đồng bộ (v1.14).</summary>
    public FakeTosSource Invoice(string day, decimal amount, int invoices = 1)
    {
        Revenue.Add(new RevenueDaily { Day = Day(day), Invoices = invoices, Amount = amount });
        return this;
    }

    /// <summary>Số lao động có chấm công trong tháng (<paramref name="month"/> dạng yyyy-MM): số đã có trong DB, không qua đồng bộ (v1.14).</summary>
    public FakeTosSource Workers(string month, int headcount)
    {
        Staff.Add(new StaffMonthly { Month = Day(month + "-01"), Headcount = headcount });
        return this;
    }

    private static IEnumerable<long> Split(long total, int parts)
    {
        var each = total / parts;
        for (var i = 0; i < parts; i++) yield return i == 0 ? total - each * (parts - 1) : each;
    }

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);

    private static DateTime? Time(string? value) => value is null ? null : DateTime.Parse(value, CultureInfo.InvariantCulture);
}

public sealed class FakeQuayJob
{
    public decimal Id { get; set; }
    public DateTime? Fdate { get; set; }
    public string ShipKey { get; set; } = "";
    public string? OprId { get; set; }
    public string? JobType { get; set; }
    public string CntrClass { get; set; } = "1";
    public string? Status { get; set; }
    public string? IsoSztp { get; set; }
    public string? JobStatus { get; set; } = "C";
    public DateTime? UpdateTime { get; set; } = FakeTosSource.OldUpdateTime;
    public string? DMethod { get; set; }
    public DateTime? StartDate { get; set; }
    public string? CntrNo { get; set; }
    public string? CargoType { get; set; }
    public string? CMaLoaiPt1 { get; set; }
    public string? DMethodOut { get; set; }
}

public sealed class FakeSchedule
{
    public string ShipKey { get; set; } = "";
    public string? ShipId { get; set; }
    public string? ShipYear { get; set; }
    public string? ShipVoy { get; set; }
    public string? Operator { get; set; }
    public string? Berth { get; set; }
    public DateTime? Ata { get; set; }
    public DateTime? BerthDate { get; set; }
    public DateTime? Atd { get; set; }
    public DateTime? UpdateTime { get; set; } = FakeTosSource.OldUpdateTime;
    public decimal? DisQty { get; set; }
    public decimal? LoadQty { get; set; }
    public DateTime? Etc { get; set; }
}

public sealed class FakeGateMove
{
    public Guid RowGuid { get; set; }
    public DateTime? TimeIn { get; set; }
    public DateTime? TimeOut { get; set; }
    public DateTime? UpdateTime { get; set; } = FakeTosSource.OldUpdateTime;
    public string? TruckNo { get; set; }
    public string? CntrNo { get; set; }
    public string? CJMode { get; set; }
    public string? Block { get; set; }
    public string? Bay { get; set; }
    public string? Row { get; set; }
    public string? Tier { get; set; }
    public string? Equipment { get; set; }
}

public sealed class FakeYardStay
{
    public decimal Id { get; set; }
    public DateTime? DateIn { get; set; }
    public DateTime? DateOut { get; set; }
    public DateTime? UpdateTime { get; set; } = FakeTosSource.OldUpdateTime;
    public string? CntrNo { get; set; }
    public string? IsoSztp { get; set; }
    public string? CargoType { get; set; }
    public string? OprId { get; set; }
    public string? Status { get; set; }
    public string? Block { get; set; }
    public string? CmStatus { get; set; }
    public string? LocalSzpt { get; set; }
    public string? CjMode { get; set; }
}

public sealed record FakeRoroCargoInfo(string? Maker, DateTime? DateIn, DateTime? DateOut, string? CmStatus = null, string? Block = null);

public sealed class FakeBlock
{
    public Guid RowGuid { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public decimal? Capacity { get; set; }
    public decimal? RfPlugs { get; set; }
    public bool IsVirtual { get; set; }
    public DateTime? UpdateTime { get; set; } = FakeTosSource.OldUpdateTime;
}

/// <summary>
/// Ghi số doanh thu, lao động của TOS giả vào DB lúc API khởi động (sau migrate): v1.14 thôi đồng bộ 2 nhóm số này, DB giữ số đã có.
/// Test thêm số bằng <see cref="FakeTosSource.Invoice"/>, <see cref="FakeTosSource.Workers"/> trước request đầu tiên.
/// </summary>
public sealed class LegacyFactSeeder(IDbContextFactory<PortDbContext> factory, FakeTosSource tos) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (tos.Revenue.Count == 0 && tos.Staff.Count == 0) return;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.RevenueDaily.AddRange(tos.Revenue);
        db.StaffMonthly.AddRange(tos.Staff);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>API dùng TOS giả. Mỗi instance 1 DB riêng như <see cref="DvpApiFactory"/>.</summary>
public sealed class TosSyncFactory : DvpApiFactory
{
    public FakeTosSource Tos { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services => services.AddFakeTos(Tos));
    }
}

public static class FakeTosServices
{
    public static IServiceCollection AddFakeTos(this IServiceCollection services, FakeTosSource tos) => services
        .AddSingleton<ITosSource>(tos)
        .AddSingleton(tos)
        .AddHostedService<LegacyFactSeeder>();
}
