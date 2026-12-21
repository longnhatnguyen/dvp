using System.Data;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Operations.Public;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Public;

/// <summary>
/// Tác nghiệp đã xong gom theo chuyến × ngày × kỳ ghi nhận × tác nghiệp × <see cref="Kind"/> (contract v1.19 mục 20.3), kèm số lần và giờ
/// đầu, giờ cuối (giờ TOS). Gom được theo khoảng: cộng số lần, lấy giờ đầu nhỏ nhất và giờ cuối lớn nhất của các ngày trong khoảng.
/// </summary>
/// <param name="Kind">Container: <c>DMethod_CD</c> (CY/Shipside). RoRo: <c>Manufacturer</c> (hãng xe). Chuỗi trống thay cho NULL.</param>
public sealed record WorkGroup(string ShipKey, DateOnly Day, DateOnly Month, string JobType, string Kind, int Moves, DateTime First, DateTime Last);

/// <summary>1 xe RoRo trong bãi (giờ TOS). <see cref="DateOut"/> null: chưa ra.</summary>
public sealed record YardStay(DateTime DateIn, DateTime? DateOut);

/// <summary>Tác nghiệp của 1 chuyến trong 1 khoảng: số lần, giờ đầu, giờ cuối.</summary>
public sealed record ShipWork(string ShipKey, int Moves, DateTime First, DateTime Last);

/// <summary>
/// Luật số liệu của 2 module Điều hành (contract v1.19 mục 20). Chỉ theo contract: không thêm luật làm sạch (user chốt 21/12/2026: DB test
/// là số rác, chỉ cần đủ trường). Tàu "đang ở cầu" = có BerthDate, chưa có ATD; xe/cont "trong bãi, trong cảng" = có giờ vào, chưa có giờ ra.
/// </summary>
public static class OpsRules
{
    /// <summary><c>DMethod_CD</c> của tác nghiệp qua bãi (CY). Khác <see cref="Shipside"/>: cont hạ bãi rồi mới giao/nhận.</summary>
    public const string Cy = "TAU-BAI";

    /// <summary><c>DMethod_CD</c> giao thẳng (Shipside): cont đi thẳng giữa tàu và xe, không qua bãi.</summary>
    public const string Shipside = "TAU-XE";

    public const string CyLabel = "Qua bãi (CY)";
    public const string ShipsideLabel = "Giao thẳng (Shipside)";
    public const string OtherLabel = "Khác";

    /// <summary>Nhóm CY/Shipside của 1 mã phương án (mục 20.3 <c>pd_cy</c>). Mã khác, kể cả trống (BAI-GHE/SL, SALAN-XE…), là "Khác".</summary>
    public static string CyGroup(string method) =>
        string.Equals(method.Trim(), Cy, StringComparison.OrdinalIgnoreCase) ? CyLabel
        : string.Equals(method.Trim(), Shipside, StringComparison.OrdinalIgnoreCase) ? ShipsideLabel
        : OtherLabel;

    /// <summary>Nhóm loại hàng của tồn bãi (mục 20.4 <c>now_stock_type</c>), thứ tự hiển thị.</summary>
    public static readonly IReadOnlyList<string> StockTypeGroups = ["Hàng thường", "Lạnh", "Rỗng", "Nguy hiểm, quá khổ"];

    /// <summary>RF = Lạnh; MT = Rỗng; DG, OH, OT, OW = Nguy hiểm, quá khổ; mã khác (cả trống) = Hàng thường.</summary>
    public static string StockTypeGroup(string? cargoType) => (cargoType ?? "").Trim().ToUpperInvariant() switch
    {
        "RF" => StockTypeGroups[1],
        "MT" => StockTypeGroups[2],
        "DG" or "OH" or "OT" or "OW" => StockTypeGroups[3],
        _ => StockTypeGroups[0],
    };

    /// <summary>TEU theo ký tự đầu <c>ISO_SZTP</c> như mục 12.2.</summary>
    public static int Teu(string? isoSztp) => TosRules.TeuPerBox(string.IsNullOrEmpty(isoSztp) ? "" : isoSztp[..1]);

    /// <summary>Cont trong bãi lâu hơn chừng này ngày được đếm riêng ở bảng của thẻ lấp đầy bãi.</summary>
    public const int LongStayDays = 90;

    /// <summary>Hãng xe trống.</summary>
    public const string UnknownMaker = "Chưa rõ";

    /// <summary>Vị trí <c>cBlock-cBay-cRow-cTier</c>, bỏ phần trống; null khi trống cả.</summary>
    public static string? Location(params string?[] parts)
    {
        var text = string.Join("-", parts.Select(p => p?.Trim()).Where(p => !string.IsNullOrEmpty(p)));
        return text.Length == 0 ? null : text;
    }

    /// <summary>
    /// Năng suất theo tác nghiệp (mục 20.3): mỗi chuyến, số lần ÷ số giờ từ lần đầu tới lần cuối của chính các tác nghiệp đó; gộp nhiều chuyến
    /// = Σ lần ÷ Σ giờ. Chuyến có &lt; 2 lần hoặc 0 giờ không tính; dòng không có chuyến (ShipKey trống) không tính. Null khi không còn chuyến nào.
    /// </summary>
    public static double? Productivity(IEnumerable<ShipWork> work)
    {
        double moves = 0, hours = 0;
        foreach (var ship in work.Where(w => w.ShipKey.Length > 0)
                     .GroupBy(w => w.ShipKey, StringComparer.OrdinalIgnoreCase)
                     .Select(g => (Moves: g.Sum(x => x.Moves), Hours: (g.Max(x => x.Last) - g.Min(x => x.First)).TotalHours)))
        {
            if (ship.Moves < 2 || ship.Hours <= 0) continue;
            moves += ship.Moves;
            hours += ship.Hours;
        }
        return hours > 0 ? moves / hours : null;
    }

    /// <summary>Tác nghiệp theo chuyến của các nhóm đã lọc (bỏ chiều ngày, tác nghiệp, loại).</summary>
    public static IEnumerable<ShipWork> ByShip(IEnumerable<WorkGroup> groups) =>
        groups.Select(g => new ShipWork(g.ShipKey, g.Moves, g.First, g.Last));
}

/// <summary>Kế hoạch và định mức đã nhập (contract v1.19 mục 20.5), đọc 1 lần cho 1 request.</summary>
public sealed class OpsTargetValues(IReadOnlyList<OpsTarget> rows)
{
    private readonly Dictionary<(string Key, int Year, int Month), decimal> _values =
        rows.ToDictionary(r => (r.Key, r.Year, r.Month), r => r.Value);

    public static readonly OpsTargetValues Empty = new([]);

    /// <summary>Định mức, chuẩn, sức chứa (Year = Month = 0); null khi chưa nhập.</summary>
    public double? Norm(string key) => _values.TryGetValue((key, 0, 0), out var v) ? (double)v : null;

    public double? Plan(string key, int year, int month) => _values.TryGetValue((key, year, month), out var v) ? (double)v : null;

    /// <summary>
    /// Kế hoạch của 1 khoảng (mục 20.3): tổng kế hoạch các tháng chạm khoảng, tháng chỉ phủ một phần lấy kế hoạch tháng × số ngày phủ ÷ số
    /// ngày của tháng (phân bổ đều theo ngày). Thiếu kế hoạch của bất kỳ tháng nào chạm khoảng → null.
    /// </summary>
    public double? PlanFor(string key, DateRange r)
    {
        double total = 0;
        for (var m = TosRules.MonthOf(r.Start); m <= r.End; m = m.AddMonths(1))
        {
            if (Plan(key, m.Year, m.Month) is not { } plan) return null;
            var monthEnd = m.AddMonths(1).AddDays(-1);
            var from = m < r.Start ? r.Start : m;
            var to = monthEnd > r.End ? r.End : monthEnd;
            var covered = to.DayNumber - from.DayNumber + 1;
            total += plan * covered / DateTime.DaysInMonth(m.Year, m.Month);
        }
        return total;
    }
}

/// <summary>Đọc bản chép thô (schema <c>tos</c>) bằng ADO.NET: câu gom nhóm, tham số hoá, tên bảng/cột là hằng trong code.</summary>
public static class OpsSql
{
    private const int TimeoutSeconds = 120;

    public static async Task<List<T>> ListAsync<T>(
        SqlConnection connection, string sql, SqlParameter[] parameters, Func<SqlDataReader, T> map, CancellationToken ct)
    {
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = TimeoutSeconds };
        command.Parameters.AddRange(parameters);
        var rows = new List<T>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) rows.Add(map(reader));
        return rows;
    }

    public static SqlParameter Time(string name, DateTime value) => new(name, SqlDbType.DateTime) { Value = value };

    public static string? NullableString(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    public static DateTime? NullableDate(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDateTime(i);

    /// <summary>Kỳ ghi nhận của dòng tác nghiệp: như <see cref="SyncedFactSource.ContainersAsync"/> (sửa tay, mặc định, không có chuyến thì tháng tác nghiệp).</summary>
    private static string Month(string fdate) =>
        $"COALESCE(v.ManualPeriod, v.DefaultPeriod, DATEFROMPARTS(YEAR({fdate}), MONTH({fdate}), 1))";

    /// <summary>
    /// Container dỡ, xếp đã xong (mục 20.3: năng suất Nhập = DS, Xuất = LD, Bình quân = tác nghiệp tính sản lượng; CY/Shipside = dỡ/xếp).
    /// Dòng có ngày tác nghiệp trong cửa sổ hoặc kỳ ghi nhận trong cửa sổ. ShipKey nối VesselVisits theo collation của DB (bản chép giữ
    /// collation TOS).
    /// </summary>
    public static readonly string ContainerWork = $"""
        SELECT w.ShipKey, w.Day, w.Month, w.JobType, w.Kind, COUNT(*), MIN(w.Fdate), MAX(w.Fdate)
        FROM (
            SELECT ISNULL(q.ShipKey, N'') COLLATE DATABASE_DEFAULT AS ShipKey, CAST(q.Fdate AS date) AS Day, {Month("q.Fdate")} AS Month,
                   q.Job_Type_RF COLLATE DATABASE_DEFAULT AS JobType, ISNULL(q.DMethod_CD, N'') COLLATE DATABASE_DEFAULT AS Kind, q.Fdate
            FROM {TosRawTables.Schema}.QUAYJOB AS q
            LEFT JOIN {PortDbContext.Schema}.VesselVisits AS v ON v.ShipKey = q.ShipKey COLLATE DATABASE_DEFAULT
            WHERE q.Job_Status = N'C' AND q.Job_Type_RF IN (N'{TosRules.Discharge}', N'{TosRules.Load}') AND q.Fdate IS NOT NULL) AS w
        WHERE (w.Day >= @start AND w.Day <= @end) OR (w.Month >= @start AND w.Month <= @end)
        GROUP BY w.ShipKey, w.Day, w.Month, w.JobType, w.Kind;
        """;

    /// <summary>
    /// Tác nghiệp RoRo đã xong (mọi tác nghiệp, như <c>roro_units</c>), nối chi tiết hàng lấy chuyến và hãng xe. Dòng không nối được vẫn là 1
    /// xe (hãng trống, không có chuyến: không vào năng suất).
    /// </summary>
    public static readonly string RoroWork = $"""
        SELECT w.ShipKey, w.Day, w.Month, w.JobType, w.Kind, COUNT(*), MIN(w.Fdate), MAX(w.Fdate)
        FROM (
            SELECT ISNULL(cd.ShipKey, N'') COLLATE DATABASE_DEFAULT AS ShipKey, CAST(rq.Fdate AS date) AS Day, {Month("rq.Fdate")} AS Month,
                   ISNULL(rq.Job_Type_RF, N'') COLLATE DATABASE_DEFAULT AS JobType,
                   ISNULL(LTRIM(RTRIM(cd.Manufacturer)), N'') COLLATE DATABASE_DEFAULT AS Kind, rq.Fdate
            FROM {TosRawTables.Schema}.RORO_QUAYJOB AS rq
            LEFT JOIN {TosRawTables.Schema}.RORO_CARGO_DETAILS AS cd ON cd.rowguid = TRY_CAST(rq.MASTER_ROWGUID AS uniqueidentifier)
            LEFT JOIN {PortDbContext.Schema}.VesselVisits AS v ON v.ShipKey = cd.ShipKey COLLATE DATABASE_DEFAULT
            WHERE rq.Job_Status = N'C' AND rq.Fdate IS NOT NULL) AS w
        WHERE (w.Day >= @start AND w.Day <= @end) OR (w.Month >= @start AND w.Month <= @end)
        GROUP BY w.ShipKey, w.Day, w.Month, w.JobType, w.Kind;
        """;

    /// <summary>Xe RoRo có ở bãi lúc nào đó trong cửa sổ (vào trước cuối cửa sổ, chưa ra hoặc ra sau đầu cửa sổ).</summary>
    public static readonly string RoroYard = $"""
        SELECT cd.DateIn, cd.DateOut FROM {TosRawTables.Schema}.RORO_CARGO_DETAILS AS cd
        WHERE cd.DateIn IS NOT NULL AND cd.DateIn < @endExclusive AND (cd.DateOut IS NULL OR cd.DateOut >= @startTime);
        """;

    public static WorkGroup ReadWork(SqlDataReader r) => new(
        r.GetString(0).Trim(), DateOnly.FromDateTime(r.GetDateTime(1)), DateOnly.FromDateTime(r.GetDateTime(2)), r.GetString(3).Trim(),
        r.GetString(4).Trim(), r.GetInt32(5), r.GetDateTime(6), r.GetDateTime(7));
}

public sealed partial class SyncedFactSource
{
    public Task<IReadOnlyList<WorkGroup>> ContainerWorkAsync(DateRange window, CancellationToken ct) =>
        WorkAsync(OpsSql.ContainerWork, window, ct);

    public Task<IReadOnlyList<WorkGroup>> RoroWorkAsync(DateRange window, CancellationToken ct) => WorkAsync(OpsSql.RoroWork, window, ct);

    public async Task<IReadOnlyList<YardStay>> RoroYardAsync(DateRange window, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.OpenConnectionAsync(ct);
        return await OpsSql.ListAsync((SqlConnection)db.Database.GetDbConnection(), OpsSql.RoroYard,
            [
                OpsSql.Time("@startTime", window.Start.ToDateTime(TimeOnly.MinValue)),
                OpsSql.Time("@endExclusive", window.End.AddDays(1).ToDateTime(TimeOnly.MinValue)),
            ],
            r => new YardStay(r.GetDateTime(0), OpsSql.NullableDate(r, 1)), ct);
    }

    public async Task<OpsTargetValues> TargetsAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return new OpsTargetValues(await db.OpsTargets.AsNoTracking().ToListAsync(ct));
    }

    private async Task<IReadOnlyList<WorkGroup>> WorkAsync(string sql, DateRange window, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.OpenConnectionAsync(ct);
        return await OpsSql.ListAsync((SqlConnection)db.Database.GetDbConnection(), sql,
            [
                new SqlParameter("@start", SqlDbType.Date) { Value = window.Start.ToDateTime(TimeOnly.MinValue) },
                new SqlParameter("@end", SqlDbType.Date) { Value = window.End.ToDateTime(TimeOnly.MinValue) },
            ],
            OpsSql.ReadWork, ct);
    }
}
