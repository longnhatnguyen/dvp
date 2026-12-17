using System.Data;
using Microsoft.Data.SqlClient;

namespace DvpDashboard.Api.Data.Tos;

/// <summary>
/// Đọc TOS bằng ADO.NET. TOS là hệ thống đang chạy và login hiện có quyền ghi, nên ở đây tự giới hạn:
/// chỉ câu SELECT viết sẵn, tham số hoá; <c>READ UNCOMMITTED</c> để không giữ khoá trên bảng của TOS;
/// không bảng tạm, không view, không proc, không linked server. Gom nhóm ngay trên TOS, chỉ kéo về số đã tổng hợp.
/// Chuỗi kết nối ở <c>ConnectionStrings:Tos</c> (User Secrets khi phát triển), không nằm trong repo.
/// </summary>
public sealed class SqlTosSource(IConfiguration config) : ITosSource
{
    public const string ConnectionName = "Tos";

    /// <summary>QUAYJOB không có chỉ mục theo Fdate nên mỗi lần quét cả bảng (~1,9 triệu dòng, đo được vài giây).</summary>
    private const int CommandTimeoutSeconds = 300;

    private const string ReadUncommitted = "SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;\n";

    // Gom theo chính các biểu thức ISNULL/LEFT: NULL và chuỗi trống phải rơi vào cùng 1 nhóm, không thì sinh 2 dòng trùng khoá.
    private const string ContainerSql = ReadUncommitted + """
        SELECT CAST(q.Fdate AS date) AS WorkDate,
               ISNULL(q.ShipKey, N'') AS ShipKey,
               ISNULL(q.OprID, N'') AS OprID,
               ISNULL(q.Job_Type_RF, N'') AS JobType,
               ISNULL(q.CntrClass, N'') AS CntrClass,
               ISNULL(q.Status, N'') AS FullEmpty,
               ISNULL(LEFT(q.ISO_SZTP, 1), N'') AS Size,
               COUNT(*) AS Boxes
        FROM dbo.QUAYJOB AS q
        WHERE q.Job_Status = N'C' AND q.Fdate >= @from AND q.Fdate < @toExclusive
        GROUP BY CAST(q.Fdate AS date), ISNULL(q.ShipKey, N''), ISNULL(q.OprID, N''), ISNULL(q.Job_Type_RF, N''),
                 ISNULL(q.CntrClass, N''), ISNULL(q.Status, N''), ISNULL(LEFT(q.ISO_SZTP, 1), N'');
        """;

    // LEFT JOIN: dòng tác nghiệp không nối được chi tiết hàng vẫn là 1 xe đã làm, chỉ thiếu chuyến/loại/khối lượng.
    private const string RoroSql = ReadUncommitted + """
        SELECT CAST(rq.Fdate AS date) AS WorkDate,
               ISNULL(cd.ShipKey, N'') AS ShipKey,
               ISNULL(cd.OprID, N'') AS OprID,
               ISNULL(rq.Job_Type_RF, N'') AS JobType,
               ISNULL(cd.CargoClass, N'') AS CargoClass,
               COUNT(*) AS Units,
               ISNULL(SUM(CASE WHEN cd.Weight > 0 AND cd.Weight <= @kgThreshold THEN cd.Weight END), 0) AS TonnesPart,
               ISNULL(SUM(CASE WHEN cd.Weight > @kgThreshold THEN cd.Weight END), 0) AS KgPart
        FROM dbo.RORO_QUAYJOB AS rq
        LEFT JOIN dbo.RORO_CARGO_DETAILS AS cd ON cd.rowguid = TRY_CAST(rq.MASTER_ROWGUID AS uniqueidentifier)
        WHERE rq.Job_Status = N'C' AND rq.Fdate >= @from AND rq.Fdate < @toExclusive
        GROUP BY CAST(rq.Fdate AS date), ISNULL(cd.ShipKey, N''), ISNULL(cd.OprID, N''), ISNULL(rq.Job_Type_RF, N''),
                 ISNULL(cd.CargoClass, N'');
        """;

    // CTE chỉ là truy vấn con, không tạo đối tượng nào trên TOS. Lần tác nghiệp cuối tính trên mọi ngày, không chỉ trong khoảng.
    private const string VesselSql = ReadUncommitted + """
        WITH ships AS (
            SELECT q.ShipKey FROM dbo.QUAYJOB AS q
            WHERE q.Job_Status = N'C' AND q.Fdate >= @from AND q.Fdate < @toExclusive AND q.ShipKey IS NOT NULL AND q.ShipKey <> N''
            UNION
            SELECT cd.ShipKey FROM dbo.RORO_QUAYJOB AS rq
            JOIN dbo.RORO_CARGO_DETAILS AS cd ON cd.rowguid = TRY_CAST(rq.MASTER_ROWGUID AS uniqueidentifier)
            WHERE rq.Job_Status = N'C' AND rq.Fdate >= @from AND rq.Fdate < @toExclusive AND cd.ShipKey IS NOT NULL AND cd.ShipKey <> N''
        )
        SELECT s.ShipKey, vs.ShipID, vs.ShipYear, vs.ShipVoy, vs.Opr_CD, vs.BERTH_NO, vs.ATA, vs.BerthDate, vs.ATD,
               (SELECT MAX(q2.Fdate) FROM dbo.QUAYJOB AS q2 WHERE q2.ShipKey = s.ShipKey AND q2.Job_Status = N'C') AS LastContainer,
               (SELECT MAX(rq2.Fdate) FROM dbo.RORO_QUAYJOB AS rq2
                JOIN dbo.RORO_CARGO_DETAILS AS cd2 ON cd2.rowguid = TRY_CAST(rq2.MASTER_ROWGUID AS uniqueidentifier)
                WHERE cd2.ShipKey = s.ShipKey AND rq2.Job_Status = N'C') AS LastRoro
        FROM ships AS s
        LEFT JOIN dbo.VESSEL_SCHEDULE AS vs ON vs.ShipKey = s.ShipKey;
        """;

    // DATEDIFF_BIG: ngày gõ nhầm năm (vd 1900, 2202) làm DATEDIFF(second) tràn int và hỏng cả câu. Lọc khoảng hợp lệ trong SQL
    // (ngưỡng nhận qua tham số từ TosRules) để chỉ kéo về số đã cộng.
    private const string GateSql = ReadUncommitted + """
        SELECT CAST(g.TimeIn AS date) AS Day,
               COUNT(*) AS Trucks,
               CAST(SUM(DATEDIFF_BIG(second, g.TimeIn, g.TimeOut)) / 60.0 AS decimal(19, 4)) AS Minutes
        FROM dbo.GATE_MONITOR AS g
        WHERE g.TimeIn >= @from AND g.TimeIn < @toExclusive AND g.TimeOut > g.TimeIn
          AND DATEDIFF_BIG(second, g.TimeIn, g.TimeOut) <= @maxSeconds
        GROUP BY CAST(g.TimeIn AS date);
        """;

    private const string DwellSql = ReadUncommitted + """
        SELECT CAST(c.DateOut AS date) AS Day,
               COUNT(*) AS Containers,
               CAST(SUM(DATEDIFF_BIG(second, c.DateIn, c.DateOut)) / 86400.0 AS decimal(19, 4)) AS Days
        FROM dbo.CNTR_DETAILS AS c
        WHERE c.DateOut >= @from AND c.DateOut < @toExclusive AND c.DateOut > c.DateIn
          AND DATEDIFF_BIG(second, c.DateIn, c.DateOut) <= @maxSeconds
        GROUP BY CAST(c.DateOut AS date);
        """;

    // Tiền tệ trống coi là VND. Hoá đơn ngoại tệ thiếu RATE cho ra NULL và không được cộng (dữ liệu thật 2024–2026 không có dòng nào như vậy).
    private const string RevenueSql = ReadUncommitted + """
        SELECT CAST(v.INV_DATE AS date) AS Day,
               COUNT(*) AS Invoices,
               CAST(ISNULL(SUM(CASE WHEN ISNULL(v.CURRENCYID, @localCurrency) = @localCurrency THEN v.AMOUNT ELSE v.AMOUNT * v.RATE END), 0)
                    AS decimal(19, 2)) AS Amount
        FROM dbo.INV_VAT AS v
        WHERE v.INV_DATE >= @from AND v.INV_DATE < @toExclusive AND v.CancelDate IS NULL
          AND ISNULL(v.PAYMENT_STATUS, N'') <> @cancelled
        GROUP BY CAST(v.INV_DATE AS date);
        """;

    // Không có MaCanBo1 thì không đếm được là ai. Collation của TOS không phân biệt hoa thường và bỏ khoảng trắng cuối khi so sánh,
    // nên DISTINCT đã gộp các cách ghi khác nhau của cùng một mã.
    private const string StaffSql = ReadUncommitted + """
        SELECT DATEFROMPARTS(YEAR(t.ThuocNgay), MONTH(t.ThuocNgay), 1) AS Month,
               COUNT(DISTINCT t.MaCanBo1) AS Headcount
        FROM dbo.PR_TIMEKEEPING_DATA AS t
        WHERE t.ThuocNgay >= @from AND t.ThuocNgay < @toExclusive AND t.MaCanBo1 IS NOT NULL AND LTRIM(RTRIM(t.MaCanBo1)) <> N''
        GROUP BY DATEFROMPARTS(YEAR(t.ThuocNgay), MONTH(t.ThuocNgay), 1);
        """;

    public Task<IReadOnlyList<TosContainerGroup>> GetContainerMovesAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(ContainerSql, from, to, null, r => new TosContainerGroup(
            DateOnly.FromDateTime(r.GetDateTime(0)), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5),
            r.GetString(6), r.GetInt32(7)), ct);

    public Task<IReadOnlyList<TosRoroGroup>> GetRoroMovesAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(RoroSql, from, to, cmd => cmd.Parameters.Add(new SqlParameter("@kgThreshold", SqlDbType.Decimal)
        {
            Precision = 18, Scale = 3, Value = TosRules.RoroKgThreshold,
        }), r => new TosRoroGroup(
            DateOnly.FromDateTime(r.GetDateTime(0)), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
            r.GetInt32(5), r.GetDecimal(6), r.GetDecimal(7)), ct);

    public Task<IReadOnlyList<TosVessel>> GetVesselsAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(VesselSql, from, to, null, r =>
        {
            DateTime? lastContainer = NullableDate(r, 9), lastRoro = NullableDate(r, 10);
            var lastWork = lastContainer is null ? lastRoro : lastRoro is null || lastContainer > lastRoro ? lastContainer : lastRoro;
            return new TosVessel(r.GetString(0), NullableString(r, 1), NullableString(r, 2), NullableString(r, 3), NullableString(r, 4),
                NullableString(r, 5), NullableDate(r, 6), NullableDate(r, 7), NullableDate(r, 8), lastWork);
        }, ct);

    public Task<IReadOnlyList<TosGateDay>> GetGateDaysAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(GateSql, from, to, cmd => cmd.Parameters.Add(new SqlParameter("@maxSeconds", SqlDbType.BigInt)
        {
            Value = (long)TosRules.MaxTruckMinutes * 60,
        }), r => new TosGateDay(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetInt32(1), r.GetDecimal(2)), ct);

    public Task<IReadOnlyList<TosDwellDay>> GetDwellDaysAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(DwellSql, from, to, cmd => cmd.Parameters.Add(new SqlParameter("@maxSeconds", SqlDbType.BigInt)
        {
            Value = (long)TosRules.MaxDwellDays * 86400,
        }), r => new TosDwellDay(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetInt32(1), r.GetDecimal(2)), ct);

    public Task<IReadOnlyList<TosRevenueDay>> GetRevenueDaysAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(RevenueSql, from, to, cmd =>
        {
            cmd.Parameters.Add(new SqlParameter("@localCurrency", SqlDbType.NVarChar, 10) { Value = TosRules.LocalCurrency });
            cmd.Parameters.Add(new SqlParameter("@cancelled", SqlDbType.NVarChar, 10) { Value = TosRules.CancelledPaymentStatus });
        }, r => new TosRevenueDay(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetInt32(1), r.GetDecimal(2)), ct);

    public Task<IReadOnlyList<TosStaffMonth>> GetStaffMonthsAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync(StaffSql, from, to, null, r => new TosStaffMonth(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetInt32(1)), ct);

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, DateOnly from, DateOnly to, Action<SqlCommand>? addParameters, Func<SqlDataReader, T> map, CancellationToken ct)
    {
        await using var connection = new SqlConnection(ConnectionString());
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = CommandTimeoutSeconds;
        // Fdate là datetime giờ Việt Nam: [from 00:00, to+1 00:00) lấy trọn các ngày, không phụ thuộc phần giờ.
        command.Parameters.Add(new SqlParameter("@from", SqlDbType.DateTime) { Value = from.ToDateTime(TimeOnly.MinValue) });
        command.Parameters.Add(new SqlParameter("@toExclusive", SqlDbType.DateTime) { Value = to.AddDays(1).ToDateTime(TimeOnly.MinValue) });
        addParameters?.Invoke(command);

        var rows = new List<T>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) rows.Add(map(reader));
        return rows;
    }

    private string ConnectionString()
    {
        var raw = config.GetConnectionString(ConnectionName);
        if (string.IsNullOrWhiteSpace(raw))
            throw new TosNotConfiguredException(
                $"Chưa cấu hình kết nối TOS (ConnectionStrings:{ConnectionName}). Khi phát triển đặt bằng dotnet user-secrets.");
        // Báo cho SQL Server biết đây là phiên chỉ đọc (có tác dụng khi TOS chạy Availability Group; không hại khi không có).
        return new SqlConnectionStringBuilder(raw) { ApplicationIntent = ApplicationIntent.ReadOnly }.ConnectionString;
    }

    private static string? NullableString(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i).Trim();

    private static DateTime? NullableDate(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDateTime(i);
}

/// <summary>Thiếu chuỗi kết nối TOS. Kiểu riêng để lịch sử đồng bộ ghi được lỗi an toàn mà không phải đọc message.</summary>
public sealed class TosNotConfiguredException(string message) : InvalidOperationException(message);
