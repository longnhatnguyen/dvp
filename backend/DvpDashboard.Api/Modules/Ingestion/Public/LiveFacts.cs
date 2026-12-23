using System.Data;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Public;

/// <summary>1 dòng tác nghiệp đã xong của 1 tàu đang ở cầu theo tác nghiệp (giờ TOS). Tàu RoRo có <see cref="Total"/> = số dòng chi tiết hàng.</summary>
public sealed record BerthWork(
    string ShipKey, string? ShipId, string? Voyage, string? Operator, string? Berth, DateTime? BerthDate, int? Total,
    string JobType, int Moves, DateTime? First, DateTime? Last, int? DischargePlan, int? LoadPlan, DateTime? Etc);

/// <summary>Xe trong cảng (giờ TOS). <see cref="Total"/>: tổng số xe thoả điều kiện (danh sách chỉ lấy phần đầu).</summary>
public sealed record TruckInPort(
    string? TruckNo, string? Operation, string? CntrNo, string? Location, string? Equipment, DateTime TimeIn, long Seconds, int Total);

/// <summary>Cont trong bãi gom theo ký tự đầu ISO_SZTP × CARGO_TYPE × OprID.</summary>
public sealed record ContainerStock(string Size, string CargoType, string Operator, int Count, int LongStay);

/// <summary>Lượt xe ra cổng trong 1 khoảng: số lượt và tổng giây (luật loại như <c>truck_turnaround</c>).</summary>
public sealed record GateTotal(int Trucks, long Seconds);

/// <summary>
/// Số "hiện tại" của chế độ Hiện tại (contract v1.19 mục 20.4), đọc bản chép thô. Không thêm luật làm sạch: tàu ở cầu = có BerthDate, chưa
/// có ATD; xe trong cảng = có TimeIn, chưa có TimeOut; cont/xe trong bãi = CMStatus S hoặc Z, có DateIn, chưa có DateOut (v1.29).
/// </summary>
public static class LiveSql
{
    private const string Raw = TosRawTables.Schema;
    private const string AtBerth = "vs.BerthDate IS NOT NULL AND vs.ATD IS NULL";

    /// <summary>Tàu ở cầu có ≥ 1 tác nghiệp container dỡ/xếp đã xong.</summary>
    public static readonly string ContainerBerth = $"""
        SELECT vs.ShipKey, vs.ShipID, vs.ShipVoy, vs.Opr_CD, vs.BERTH_NO, vs.BerthDate, CAST(NULL AS int),
               q.Job_Type_RF, COUNT(*), MIN(q.Fdate), MAX(q.Fdate),
               CAST(CASE WHEN vs.DIS_QTY > 0 THEN vs.DIS_QTY END AS int), CAST(CASE WHEN vs.LOAD_QTY > 0 THEN vs.LOAD_QTY END AS int), vs.ETC
        FROM {Raw}.VESSEL_SCHEDULE AS vs
        JOIN {Raw}.QUAYJOB AS q ON q.ShipKey = vs.ShipKey
        WHERE {AtBerth} AND q.Job_Status = N'C' AND q.Job_Type_RF IN (N'{TosRules.Discharge}', N'{TosRules.Load}') AND q.Fdate IS NOT NULL
        GROUP BY vs.ShipKey, vs.ShipID, vs.ShipVoy, vs.Opr_CD, vs.BERTH_NO, vs.BerthDate, q.Job_Type_RF, vs.DIS_QTY, vs.LOAD_QTY, vs.ETC;
        """;

    /// <summary>Tàu ở cầu có ≥ 1 dòng chi tiết hàng RoRo; tác nghiệp đã xong (mọi loại) nối chi tiết. Tàu chưa làm xe nào: 1 dòng JobType trống, 0 lần.</summary>
    public static readonly string RoroBerth = $"""
        SELECT vs.ShipKey, vs.ShipID, vs.ShipVoy, vs.Opr_CD, vs.BERTH_NO, vs.BerthDate, c.Total,
               ISNULL(w.JobType, N''), ISNULL(w.Moves, 0), w.First, w.Last, c.Inbound, c.Outbound, vs.ETC
        FROM {Raw}.VESSEL_SCHEDULE AS vs
        JOIN (SELECT ShipKey, COUNT(*) AS Total, COUNT(CASE WHEN CargoClass = N'1' THEN 1 END) AS Inbound,
                     COUNT(CASE WHEN CargoClass = N'3' THEN 1 END) AS Outbound
              FROM {Raw}.RORO_CARGO_DETAILS WHERE ShipKey IS NOT NULL GROUP BY ShipKey) AS c
            ON c.ShipKey = vs.ShipKey
        LEFT JOIN (
            SELECT cd.ShipKey, ISNULL(rq.Job_Type_RF, N'') AS JobType, COUNT(*) AS Moves, MIN(rq.Fdate) AS First, MAX(rq.Fdate) AS Last
            FROM {Raw}.RORO_QUAYJOB AS rq
            JOIN {Raw}.RORO_CARGO_DETAILS AS cd ON cd.rowguid = TRY_CAST(rq.MASTER_ROWGUID AS uniqueidentifier)
            WHERE rq.Job_Status = N'C' AND rq.Fdate IS NOT NULL
            GROUP BY cd.ShipKey, ISNULL(rq.Job_Type_RF, N'')) AS w ON w.ShipKey = vs.ShipKey
        WHERE {AtBerth};
        """;

    /// <summary>
    /// Xe vào cổng trước <c>@asOf</c>, chưa ra, đã ở ≥ <c>@minSeconds</c>. Lâu nhất trước, tối đa <c>@top</c> dòng, kèm tổng số.
    /// DATEDIFF_BIG: TimeIn gõ nhầm năm (vd 1900) làm DATEDIFF tràn int.
    /// </summary>
    public static readonly string Trucks = $"""
        SELECT x.TruckNo, x.CJMode_CD, x.CntrNo, x.cBlock, x.cBay, x.cRow, x.cTier, x.EQU_NO, x.TimeIn, x.Seconds, x.Total
        FROM (
            SELECT g.TruckNo, g.CJMode_CD, g.CntrNo, g.cBlock, g.cBay, g.cRow, g.cTier, g.EQU_NO, g.TimeIn, g.rowguid, d.Seconds,
                   COUNT(*) OVER () AS Total,
                   ROW_NUMBER() OVER (PARTITION BY CASE WHEN d.Seconds >= 86400 THEN 1 ELSE 0 END ORDER BY g.TimeIn, g.rowguid) AS RowNo
            FROM {Raw}.GATE_MONITOR AS g
            CROSS APPLY (SELECT DATEDIFF_BIG(second, g.TimeIn, @asOf) AS Seconds) AS d
            WHERE g.TimeIn IS NOT NULL AND g.TimeOut IS NULL AND g.TimeIn <= @asOf AND d.Seconds >= @minSeconds
        ) AS x
        WHERE x.RowNo <= @top
        ORDER BY x.TimeIn, x.rowguid;
        """;

    /// <summary>Lượt ra cổng từ mỗi mốc <c>@s0..@s4</c> tới <c>@asOf</c>: bỏ lượt TimeOut ≤ TimeIn hoặc quá <see cref="TosRules.MaxTruckMinutes"/>.</summary>
    public static string GateTotals(int starts)
    {
        var columns = string.Join(",\n       ", Enumerable.Range(0, starts).Select(i =>
            $"COUNT(CASE WHEN g.TimeOut >= @s{i} THEN 1 END), ISNULL(SUM(CASE WHEN g.TimeOut >= @s{i} THEN DATEDIFF_BIG(second, g.TimeIn, g.TimeOut) END), 0)"));
        return $"""
            SELECT {columns}
            FROM {Raw}.GATE_MONITOR AS g
            WHERE g.TimeOut >= @from AND g.TimeOut <= @asOf AND g.TimeOut > g.TimeIn AND DATEDIFF_BIG(second, g.TimeIn, g.TimeOut) <= @maxSeconds;
            """;
    }

    /// <summary>
    /// Tác nghiệp container dỡ/xếp đã xong theo chuyến × ngày, chỉ lọc ngày tác nghiệp (năng suất BQ của chế độ Hiện tại). Không nối
    /// VesselVisits, không lọc kỳ ghi nhận như <see cref="OpsSql.ContainerWork"/>: đo 21/12 trên DB dev 0,1 s thay vì 0,5 s.
    /// </summary>
    public static readonly string ContainerWorkByDay = $"""
        SELECT ISNULL(q.ShipKey, N''), CAST(q.Fdate AS date), CAST(q.Fdate AS date), q.Job_Type_RF, N'', COUNT(*), MIN(q.Fdate), MAX(q.Fdate)
        FROM {Raw}.QUAYJOB AS q
        WHERE q.Job_Status = N'C' AND q.Job_Type_RF IN (N'{TosRules.Discharge}', N'{TosRules.Load}')
          AND q.Fdate >= @startTime AND q.Fdate < @endExclusive
        GROUP BY ISNULL(q.ShipKey, N''), CAST(q.Fdate AS date), q.Job_Type_RF;
        """;

    public static readonly string ContainerStock = $"""
        SELECT LEFT(ISNULL(c.ISO_SZTP, N''), 1), ISNULL(c.CARGO_TYPE, N''), ISNULL(c.OprID, N''), COUNT(*),
               COUNT(CASE WHEN c.DateIn < @longStay THEN 1 END)
        FROM {Raw}.CNTR_DETAILS AS c
        WHERE c.CMStatus IN ({TosRules.InYardStatuses}) AND c.DateIn IS NOT NULL AND c.DateOut IS NULL
        GROUP BY LEFT(ISNULL(c.ISO_SZTP, N''), 1), ISNULL(c.CARGO_TYPE, N''), ISNULL(c.OprID, N'');
        """;

    /// <summary>Danh mục loại hàng. Đọc riêng, không JOIN vào tồn bãi: mã trùng trong danh mục sẽ nhân đôi số cont.</summary>
    public static readonly string CargoTypes = $"SELECT ISNULL(t.Code, N''), ISNULL(t.Description, N'') FROM {Raw}.CARGO_TYPE AS t;";

    /// <summary>Sức chứa (ô 20') các khối thật; null khi chưa có khối nào.</summary>
    public static readonly string YardCapacity = $"SELECT SUM(b.CAPACITY) FROM {Raw}.BLOCK AS b WHERE b.IS_VIRTUAL = 0;";

    /// <summary>Sức chứa bãi ô tô (xe) = Σ bay × hàng: <c>RORO_BLOCK.CAPACITY</c> của TOS đang là 0 (v1.29). Null khi chưa có khối nào đủ số.</summary>
    public static readonly string RoroYardCapacity = $"SELECT SUM(b.MXBAY * b.MXROW) FROM {Raw}.RORO_BLOCK AS b;";

    public static readonly string RoroStock = $"""
        SELECT ISNULL(LTRIM(RTRIM(cd.Manufacturer)), N''), COUNT(*)
        FROM {Raw}.RORO_CARGO_DETAILS AS cd
        WHERE cd.CMStatus IN ({TosRules.InYardStatuses}) AND cd.DateIn IS NOT NULL AND cd.DateOut IS NULL
        GROUP BY ISNULL(LTRIM(RTRIM(cd.Manufacturer)), N'');
        """;

    public static BerthWork ReadBerth(SqlDataReader r) => new(
        r.GetString(0).Trim(), OpsSql.NullableString(r, 1)?.Trim(), OpsSql.NullableString(r, 2)?.Trim(), OpsSql.NullableString(r, 3)?.Trim(),
        OpsSql.NullableString(r, 4)?.Trim(), OpsSql.NullableDate(r, 5), r.IsDBNull(6) ? null : r.GetInt32(6),
        r.GetString(7).Trim(), r.GetInt32(8), OpsSql.NullableDate(r, 9), OpsSql.NullableDate(r, 10),
        r.IsDBNull(11) ? null : r.GetInt32(11), r.IsDBNull(12) ? null : r.GetInt32(12), OpsSql.NullableDate(r, 13));

    public static TruckInPort ReadTruck(SqlDataReader r) => new(
        Trimmed(r, 0), Trimmed(r, 1), Trimmed(r, 2), OpsRules.Location(Trimmed(r, 3), Trimmed(r, 4), Trimmed(r, 5), Trimmed(r, 6)),
        Trimmed(r, 7), r.GetDateTime(8), r.GetInt64(9), r.GetInt32(10));

    private static string? Trimmed(SqlDataReader r, int i) => OpsSql.NullableString(r, i)?.Trim() is { Length: > 0 } s ? s : null;
}

public sealed partial class SyncedFactSource
{
    public Task<List<BerthWork>> ContainerBerthAsync(CancellationToken ct) => LiveAsync(LiveSql.ContainerBerth, [], LiveSql.ReadBerth, ct);

    public Task<List<BerthWork>> RoroBerthAsync(CancellationToken ct) => LiveAsync(LiveSql.RoroBerth, [], LiveSql.ReadBerth, ct);

    public Task<List<TruckInPort>> TrucksInPortAsync(DateTime asOf, double minMinutes, int top, CancellationToken ct) =>
        LiveAsync(LiveSql.Trucks,
            [
                OpsSql.Time("@asOf", asOf),
                new SqlParameter("@minSeconds", SqlDbType.BigInt) { Value = (long)Math.Ceiling(minMinutes * 60) },
                new SqlParameter("@top", SqlDbType.Int) { Value = top },
            ],
            LiveSql.ReadTruck, ct);

    /// <summary>Tổng lượt ra cổng từ mỗi mốc tới <paramref name="asOf"/>, cùng thứ tự <paramref name="starts"/>.</summary>
    public async Task<IReadOnlyList<GateTotal>> GateTotalsAsync(IReadOnlyList<DateTime> starts, DateTime asOf, CancellationToken ct)
    {
        var parameters = starts.Select((s, i) => OpsSql.Time($"@s{i}", s)).ToList();
        parameters.Add(OpsSql.Time("@from", starts.Min()));
        parameters.Add(OpsSql.Time("@asOf", asOf));
        parameters.Add(new SqlParameter("@maxSeconds", SqlDbType.BigInt) { Value = (long)TosRules.MaxTruckMinutes * 60 });
        var rows = await LiveAsync(LiveSql.GateTotals(starts.Count), [.. parameters],
            r => Enumerable.Range(0, starts.Count).Select(i => new GateTotal(r.GetInt32(2 * i), r.GetInt64(2 * i + 1))).ToList(), ct);
        return rows.Single();
    }

    public Task<List<WorkGroup>> ContainerWorkByDayAsync(DateRange window, CancellationToken ct) =>
        LiveAsync(LiveSql.ContainerWorkByDay,
            [
                OpsSql.Time("@startTime", window.Start.ToDateTime(TimeOnly.MinValue)),
                OpsSql.Time("@endExclusive", window.End.AddDays(1).ToDateTime(TimeOnly.MinValue)),
            ],
            OpsSql.ReadWork, ct);

    public Task<List<ContainerStock>> ContainerStockAsync(DateTime asOf, CancellationToken ct) =>
        LiveAsync(LiveSql.ContainerStock, [OpsSql.Time("@longStay", asOf.AddDays(-OpsRules.LongStayDays))],
            r => new ContainerStock(r.GetString(0).Trim(), r.GetString(1).Trim(), r.GetString(2).Trim(), r.GetInt32(3), r.GetInt32(4)), ct);

    /// <summary>Mã loại hàng → diễn giải của TOS, không phân biệt hoa thường.</summary>
    public async Task<IReadOnlyDictionary<string, string>> CargoTypesAsync(CancellationToken ct) =>
        (await LiveAsync(LiveSql.CargoTypes, [], r => (Code: r.GetString(0).Trim(), Name: r.GetString(1).Trim()), ct))
            .GroupBy(t => t.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

    public async Task<double?> YardCapacityAsync(CancellationToken ct) =>
        (await LiveAsync(LiveSql.YardCapacity, [], r => r.IsDBNull(0) ? (double?)null : (double)r.GetDecimal(0), ct)).Single();

    public async Task<double?> RoroYardCapacityAsync(CancellationToken ct) =>
        (await LiveAsync(LiveSql.RoroYardCapacity, [], r => r.IsDBNull(0) ? (double?)null : Convert.ToDouble(r.GetValue(0)), ct)).Single();

    public Task<List<(string Maker, int Count)>> RoroStockAsync(CancellationToken ct) =>
        LiveAsync(LiveSql.RoroStock, [], r => (r.GetString(0), r.GetInt32(1)), ct);

    private async Task<List<T>> LiveAsync<T>(string sql, SqlParameter[] parameters, Func<SqlDataReader, T> map, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.OpenConnectionAsync(ct);
        return await OpsSql.ListAsync((SqlConnection)db.Database.GetDbConnection(), sql, parameters, map, ct);
    }
}
