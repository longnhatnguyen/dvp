using System.Data;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using Microsoft.Data.SqlClient;

namespace DvpDashboard.Api.Modules.Ingestion.Tos;

/// <summary>
/// Gom số từ bản chép thô (schema <c>tos</c>) cho các ngày phải tính lại của 1 lần đồng bộ (contract v1.14 mục 12.1 bước 5): mọi ngày trong
/// [from, to] và các ngày trong bảng tạm của <see cref="TosRawCopy"/>. Câu gom giữ nguyên câu từng chạy trên TOS (v1.6–v1.13): bản chép giữ
/// collation của TOS nên GROUP BY, JOIN gộp chuỗi khác hoa thường và khoảng trắng cuối y như trước. Định nghĩa số (TEU, tấn, kỳ ghi nhận)
/// vẫn chỉ ở <see cref="TosRules"/>: SQL ở đây chỉ gom nhóm, lọc <c>Job_Status</c> và ngưỡng nhận qua tham số.
/// </summary>
public static class LocalFacts
{
    private const int TimeoutSeconds = 600;
    private const string Raw = TosRawTables.Schema;

    private static string Days(string column, string extraDays) =>
        $"(({column} >= @from AND {column} < @toExclusive) OR CAST({column} AS date) IN (SELECT Day FROM {extraDays}))";

    // Gom theo chính các biểu thức ISNULL/LEFT: NULL và chuỗi trống phải rơi vào cùng 1 nhóm, không thì sinh 2 dòng trùng khoá.
    private static readonly string ContainerSql = $"""
        SELECT CAST(q.Fdate AS date) AS WorkDate,
               ISNULL(q.ShipKey, N'') AS ShipKey,
               ISNULL(q.OprID, N'') AS OprID,
               ISNULL(q.Job_Type_RF, N'') AS JobType,
               ISNULL(q.CntrClass, N'') AS CntrClass,
               ISNULL(q.Status, N'') AS FullEmpty,
               ISNULL(LEFT(q.ISO_SZTP, 1), N'') AS Size,
               COUNT(*) AS Boxes
        FROM {Raw}.QUAYJOB AS q
        WHERE q.Job_Status = N'C' AND {Days("q.Fdate", TosRawCopy.ContainerDays)}
        GROUP BY CAST(q.Fdate AS date), ISNULL(q.ShipKey, N''), ISNULL(q.OprID, N''), ISNULL(q.Job_Type_RF, N''),
                 ISNULL(q.CntrClass, N''), ISNULL(q.Status, N''), ISNULL(LEFT(q.ISO_SZTP, 1), N'');
        """;

    // LEFT JOIN: dòng tác nghiệp không nối được chi tiết hàng vẫn là 1 xe đã làm, chỉ thiếu chuyến/loại/khối lượng.
    private static readonly string RoroSql = $"""
        SELECT CAST(rq.Fdate AS date) AS WorkDate,
               ISNULL(cd.ShipKey, N'') AS ShipKey,
               ISNULL(cd.OprID, N'') AS OprID,
               ISNULL(rq.Job_Type_RF, N'') AS JobType,
               ISNULL(cd.CargoClass, N'') AS CargoClass,
               COUNT(*) AS Units,
               ISNULL(SUM(CASE WHEN cd.Weight > 0 AND cd.Weight <= @kgThreshold THEN cd.Weight END), 0) AS TonnesPart,
               ISNULL(SUM(CASE WHEN cd.Weight > @kgThreshold THEN cd.Weight END), 0) AS KgPart
        FROM {Raw}.RORO_QUAYJOB AS rq
        LEFT JOIN {Raw}.RORO_CARGO_DETAILS AS cd ON cd.rowguid = TRY_CAST(rq.MASTER_ROWGUID AS uniqueidentifier)
        WHERE rq.Job_Status = N'C' AND {Days("rq.Fdate", TosRawCopy.RoroDays)}
        GROUP BY CAST(rq.Fdate AS date), ISNULL(cd.ShipKey, N''), ISNULL(cd.OprID, N''), ISNULL(rq.Job_Type_RF, N''),
                 ISNULL(cd.CargoClass, N'');
        """;

    // DATEDIFF_BIG: ngày gõ nhầm năm (vd 1900, 2202) làm DATEDIFF(second) tràn int và hỏng cả câu.
    private static readonly string GateSql = $"""
        SELECT CAST(g.TimeIn AS date) AS Day,
               COUNT(*) AS Trucks,
               CAST(SUM(DATEDIFF_BIG(second, g.TimeIn, g.TimeOut)) / 60.0 AS decimal(19, 4)) AS Minutes
        FROM {Raw}.GATE_MONITOR AS g
        WHERE {Days("g.TimeIn", TosRawCopy.GateDays)} AND g.TimeOut > g.TimeIn
          AND DATEDIFF_BIG(second, g.TimeIn, g.TimeOut) <= @maxSeconds
        GROUP BY CAST(g.TimeIn AS date);
        """;

    private static readonly string DwellSql = $"""
        SELECT CAST(c.DateOut AS date) AS Day,
               COUNT(*) AS Containers,
               CAST(SUM(DATEDIFF_BIG(second, c.DateIn, c.DateOut)) / 86400.0 AS decimal(19, 4)) AS Days
        FROM {Raw}.CNTR_DETAILS AS c
        WHERE {Days("c.DateOut", TosRawCopy.DwellDays)} AND c.DateOut > c.DateIn
          AND DATEDIFF_BIG(second, c.DateIn, c.DateOut) <= @maxSeconds
        GROUP BY CAST(c.DateOut AS date);
        """;

    // Tác nghiệp cuối tính trên mọi ngày của bản chép, không chỉ ngày tính lại. Chuyến không còn tác nghiệp xong nào thì bỏ, như câu cũ
    // trên TOS (chỉ lấy chuyến có tác nghiệp): dòng VesselVisits cũ của nó giữ nguyên.
    private static readonly string VesselSql = $"""
        SELECT s.ShipKey, vs.ShipID, vs.ShipYear, vs.ShipVoy, vs.Opr_CD, vs.BERTH_NO, vs.ATA, vs.BerthDate, vs.ATD, w.LastContainer, w.LastRoro
        FROM #ships AS s
        LEFT JOIN {Raw}.VESSEL_SCHEDULE AS vs ON vs.ShipKey = s.ShipKey
        CROSS APPLY (SELECT
            (SELECT MAX(q.Fdate) FROM {Raw}.QUAYJOB AS q WHERE q.ShipKey = s.ShipKey AND q.Job_Status = N'C') AS LastContainer,
            (SELECT MAX(rq.Fdate) FROM {Raw}.RORO_QUAYJOB AS rq
             JOIN {Raw}.RORO_CARGO_DETAILS AS cd ON cd.rowguid = TRY_CAST(rq.MASTER_ROWGUID AS uniqueidentifier)
             WHERE cd.ShipKey = s.ShipKey AND rq.Job_Status = N'C') AS LastRoro) AS w
        WHERE w.LastContainer IS NOT NULL OR w.LastRoro IS NOT NULL;
        """;

    public static Task<List<TosContainerGroup>> ContainersAsync(SqlConnection c, SqlTransaction tx, DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(c, tx, ContainerSql, Range(from, to), r => new TosContainerGroup(
            DateOnly.FromDateTime(r.GetDateTime(0)), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5),
            r.GetString(6), r.GetInt32(7)), ct);

    public static Task<List<TosRoroGroup>> RoroAsync(SqlConnection c, SqlTransaction tx, DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(c, tx, RoroSql, [.. Range(from, to), new SqlParameter("@kgThreshold", SqlDbType.Decimal)
        {
            Precision = 18, Scale = 3, Value = TosRules.RoroKgThreshold,
        }], r => new TosRoroGroup(
            DateOnly.FromDateTime(r.GetDateTime(0)), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
            r.GetInt32(5), r.GetDecimal(6), r.GetDecimal(7)), ct);

    public static Task<List<TosGateDay>> GatesAsync(SqlConnection c, SqlTransaction tx, DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(c, tx, GateSql, [.. Range(from, to), new SqlParameter("@maxSeconds", SqlDbType.BigInt)
        {
            Value = (long)TosRules.MaxTruckMinutes * 60,
        }], r => new TosGateDay(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetInt32(1), r.GetDecimal(2)), ct);

    public static Task<List<TosDwellDay>> DwellAsync(SqlConnection c, SqlTransaction tx, DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(c, tx, DwellSql, [.. Range(from, to), new SqlParameter("@maxSeconds", SqlDbType.BigInt)
        {
            Value = (long)TosRules.MaxDwellDays * 86400,
        }], r => new TosDwellDay(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetInt32(1), r.GetDecimal(2)), ct);

    /// <summary>Xoá số tổng hợp của các ngày sẽ ghi lại. Doanh thu, chấm công không còn đồng bộ (v1.14) nên không xoá.</summary>
    public static Task DeleteDaysAsync(SqlConnection c, SqlTransaction tx, DateOnly from, DateOnly to, CancellationToken ct) =>
        TosRawCopy.ExecAsync(c, tx, $"""
            DELETE FROM {PortDbContext.Schema}.ContainerDaily WHERE {Days("WorkDate", TosRawCopy.ContainerDays)};
            DELETE FROM {PortDbContext.Schema}.RoroDaily WHERE {Days("WorkDate", TosRawCopy.RoroDays)};
            DELETE FROM {PortDbContext.Schema}.GateDaily WHERE {Days("Day", TosRawCopy.GateDays)};
            DELETE FROM {PortDbContext.Schema}.DwellDaily WHERE {Days("Day", TosRawCopy.DwellDays)};
            """, Range(from, to), ct);

    /// <summary>Chuyến (ShipKey đã chuẩn hoá) có tác nghiệp xong trong bản chép, kèm lịch tàu và tác nghiệp cuối.</summary>
    public static async Task<List<TosVessel>> VesselsAsync(SqlConnection c, SqlTransaction tx, IReadOnlyCollection<string> shipKeys, CancellationToken ct)
    {
        await TosRawCopy.ExecAsync(c, tx,
            $"CREATE TABLE #ships (ShipKey nvarchar(20) COLLATE {TosRawTables.Collation} NOT NULL PRIMARY KEY);", [], ct);
        var keys = new DataTable();
        keys.Columns.Add("ShipKey", typeof(string));
        foreach (var key in shipKeys) keys.Rows.Add(key);
        using (var bulk = new SqlBulkCopy(c, SqlBulkCopyOptions.Default, tx) { DestinationTableName = "#ships", BulkCopyTimeout = TimeoutSeconds })
            await bulk.WriteToServerAsync(keys, ct);
        var vessels = await QueryAsync(c, tx, VesselSql, [], r =>
        {
            DateTime? lastContainer = NullableDate(r, 9), lastRoro = NullableDate(r, 10);
            var lastWork = lastContainer is null ? lastRoro : lastRoro is null || lastContainer > lastRoro ? lastContainer : lastRoro;
            return new TosVessel(r.GetString(0), NullableString(r, 1), NullableString(r, 2), NullableString(r, 3), NullableString(r, 4),
                NullableString(r, 5), NullableDate(r, 6), NullableDate(r, 7), NullableDate(r, 8), lastWork);
        }, ct);
        await TosRawCopy.ExecAsync(c, tx, "DROP TABLE #ships;", [], ct);
        return vessels;
    }

    // Ngày theo giờ TOS: [from 00:00, to+1 00:00) lấy trọn các ngày, không phụ thuộc phần giờ. Cột kiểu date (bảng tổng hợp) so được với
    // tham số datetime: SQL Server đổi cột date lên datetime.
    private static SqlParameter[] Range(DateOnly from, DateOnly to) =>
    [
        TosRawCopy.DateParameter("@from", from.ToDateTime(TimeOnly.MinValue)),
        TosRawCopy.DateParameter("@toExclusive", to.AddDays(1).ToDateTime(TimeOnly.MinValue)),
    ];

    private static async Task<List<T>> QueryAsync<T>(
        SqlConnection c, SqlTransaction tx, string sql, SqlParameter[] parameters, Func<SqlDataReader, T> map, CancellationToken ct)
    {
        await using var command = new SqlCommand(sql, c, tx) { CommandTimeout = TimeoutSeconds };
        command.Parameters.AddRange(parameters);
        var rows = new List<T>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) rows.Add(map(reader));
        return rows;
    }

    private static string? NullableString(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i).Trim();

    private static DateTime? NullableDate(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDateTime(i);
}
