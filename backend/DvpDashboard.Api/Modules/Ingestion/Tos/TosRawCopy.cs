using System.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using Microsoft.Data.SqlClient;

namespace DvpDashboard.Api.Modules.Ingestion.Tos;

/// <summary>
/// Kết quả bước đọc TOS vào bảng tạm của 1 lần chạy. Bước (a) chép [<see cref="RawFrom"/>, <see cref="RawTo"/>], có thể rộng hơn
/// [<see cref="From"/>, <see cref="To"/>] để giữ bất biến "bản chép đủ, liền mạch từ FirstSyncFrom tới <see cref="CopiedThrough"/>".
/// <see cref="CoverEnd"/>: <c>to</c> lớn nhất đã đồng bộ thành công, kể cả lần này (≤ <see cref="CopiedThrough"/>); ngày bị dòng sửa muộn
/// chạm mà sau ngày này thì không tính lại (bản chép của nó chưa đủ, độ phủ cũng chưa tới).
/// </summary>
/// <param name="Recopy">(v1.19) Bảng tác nghiệp có dấu chép lại (<see cref="TosRawCopy.RecopyMarkPrefix"/>): bước (a) của bảng đó chép
/// [<see cref="TosRules.FirstSyncFrom"/>, <see cref="CopiedThrough"/>] thay cho [<see cref="RawFrom"/>, <see cref="RawTo"/>].</param>
public sealed record StagedCopy(DateOnly From, DateOnly To, DateOnly RawFrom, DateOnly RawTo, DateOnly CopiedThrough, DateOnly CoverEnd,
    DateTime TosNow, IReadOnlySet<string> Recopy)
{
    /// <summary>Khoảng bước (a) của 1 bảng tác nghiệp.</summary>
    public (DateOnly From, DateOnly To) WindowOf(TosRawTable table) =>
        Recopy.Contains(table.Name) ? (TosRules.FirstSyncFrom, CopiedThrough) : (RawFrom, RawTo);
}

/// <summary>
/// Chép dòng thô TOS về schema <c>tos</c> (contract v1.14 mục 12.1 "Cách chép"). Hai giai đoạn trên cùng 1 kết nối local (bảng tạm sống
/// theo phiên):
/// <list type="number">
/// <item><see cref="StageAsync"/>: đọc TOS vào bảng tạm bằng SqlBulkCopy, chưa ghi gì vào bản chép. Lỗi ở đây không chạm số cũ.</item>
/// <item><see cref="ApplyAsync"/>: trong transaction của lần chạy, thay dòng ở bản chép và ghi các ngày ngoài [from, to] phải tính lại
/// vào bảng tạm <see cref="ContainerDays"/>, <see cref="RoroDays"/>, <see cref="GateDays"/>, <see cref="DwellDays"/>.</item>
/// </list>
/// Tên bảng, tên cột trong SQL đều lấy từ <see cref="TosRawTables"/> (hằng trong code); giá trị đi qua tham số.
/// </summary>
public sealed class TosRawCopy(ITosSource tos)
{
    /// <summary>Lấy lại dòng có <c>update_time</c> sau mốc trừ khoảng này: bù cho dòng ghi <c>update_time</c> sớm hơn lúc TOS commit.</summary>
    public static readonly TimeSpan Overlap = TimeSpan.FromMinutes(15);

    // Ngày ngoài [from, to] phải tính lại, theo bảng tổng hợp. Khác nhau theo bảng: ngày có dòng QUAYJOB đổi không làm số cổng của ngày đó
    // phải tính lại, và bản chép GATE_MONITOR của ngày đó có thể chưa từng được chép đủ.
    public const string ContainerDays = "#days_container";
    public const string RoroDays = "#days_roro";
    public const string GateDays = "#days_gate";
    public const string DwellDays = "#days_dwell";

    private const int TimeoutSeconds = 600;

    /// <summary>Số dòng tối đa của 1 câu đọc TOS (contract v1.17 mục 12.1 "Đọc theo trang").</summary>
    public const int PageSize = 5000;

    /// <summary>Nghỉ giữa 2 trang để không đọc dồn TOS đang chạy.</summary>
    public static readonly TimeSpan PagePause = TimeSpan.FromMilliseconds(200);
    private const string Raw = TosRawTables.Schema;

    /// <summary>
    /// Dòng riêng trong <c>tos.SyncWatermark</c> (không trùng tên bảng TOS nào): <c>UpdateTime</c> là 00:00 của ngày cuối bản chép đã đủ
    /// (contract v1.14 mục 12.1, <c>copiedThrough</c>). Thiếu dòng này là chưa chép lần nào theo bất biến, kể cả DB đã đồng bộ bằng bản cũ.
    /// </summary>
    public const string CopiedThroughMark = "@copiedThrough";

    /// <summary>
    /// (v1.19 mục 20.1) Dòng <c>tos.SyncWatermark</c> tên <c>@recopy:&lt;bảng&gt;</c>: bảng đó vừa được thêm cột, dòng cũ trong bản chép
    /// trống cột mới, nên lần đồng bộ thành công kế tiếp chép lại cả lịch sử của bảng (bước a từ FirstSyncFrom tới copiedThrough). Dấu tự
    /// mất khi lần đó commit (<see cref="ApplyAsync"/> ghi lại cả bảng mốc), lần đồng bộ lỗi thì dấu còn và lần sau làm lại: chép lại đúng
    /// một lần. Migration <c>OpsDhktV119</c> chép cứng chuỗi này.
    /// </summary>
    public const string RecopyMarkPrefix = "@recopy:";

    /// <param name="lastTo"><c>to</c> lớn nhất của các lần đồng bộ đã thành công trước lần này; <c>null</c> nếu chưa có.</param>
    public async Task<StagedCopy> StageAsync(SqlConnection local, DateOnly from, DateOnly to, DateOnly? lastTo, CancellationToken ct)
    {
        var marks = await ReadMarksAsync(local, ct);
        // Bất biến: bản chép đủ, liền mạch từ FirstSyncFrom tới copiedThrough, và copiedThrough ≥ mọi `to` đã thành công. Bước (b) về sau
        // tính lại ngày cũ của dòng sửa muộn (≤ CoverEnd) từ bản chép; ngày chép thiếu thì 1 dòng sửa muộn thay số cả ngày bằng số của
        // 1 dòng (review C2, I5). Lần đầu (kể cả DB đã đồng bộ bằng bản cũ: có lastTo mà chưa có bản chép) chép từ FirstSyncFrom tới
        // max(to, lastTo); các lần sau lấp khoảng hở từ copiedThrough + 1 khi `from` sau đó.
        var copied = marks.TryGetValue(CopiedThroughMark, out var copiedMark) ? DateOnly.FromDateTime(copiedMark) : (DateOnly?)null;
        var coverEnd = lastTo > to ? lastTo.Value : to;
        var (rawFrom, rawTo) = copied is { } through
            ? (through.AddDays(1) < from ? through.AddDays(1) : from, to)
            : (TosRules.FirstSyncFrom, coverEnd);
        var copiedThrough = copied > rawTo ? copied.Value : rawTo;
        var recopy = TosRawTables.Dated.Where(t => marks.ContainsKey(RecopyMarkPrefix + t.Name)).Select(t => t.Name)
            .ToHashSet(StringComparer.Ordinal);
        // Lấy giờ TOS trước khi đọc: dòng sửa trong lúc đang đọc có update_time sau mốc này, lần sau lấy lại.
        var tosNow = await tos.NowAsync(ct);
        var staged = new StagedCopy(from, to, rawFrom, rawTo, copiedThrough, coverEnd, tosNow, recopy);

        await ExecAsync(local, null, $"""
            CREATE TABLE {ContainerDays} (Day date NOT NULL PRIMARY KEY);
            CREATE TABLE {RoroDays} (Day date NOT NULL PRIMARY KEY);
            CREATE TABLE {GateDays} (Day date NOT NULL PRIMARY KEY);
            CREATE TABLE {DwellDays} (Day date NOT NULL PRIMARY KEY);
            """, [], ct);
        foreach (var table in TosRawTables.Dated)
        {
            await CreateStageAsync(local, table, Window(table), ct);
            await CreateStageAsync(local, table, Changed(table), ct);
            var (windowFrom, windowTo) = staged.WindowOf(table);
            await CopyAsync(local, TosRawQuery.Window(table, windowFrom, windowTo), Window(table), ct);
            if (marks.TryGetValue(table.Name, out var mark))
                await CopyAsync(local, TosRawQuery.Changes(table, mark - Overlap), Changed(table), ct);
            await ExecAsync(local, null, $"""
                CREATE INDEX IX_K ON {Window(table)} ([{table.Key}]);
                CREATE INDEX IX_K ON {Changed(table)} ([{table.Key}]);
                """, [], ct);
        }
        // v1.19 mục 20.1: ảnh chụp mọi cont đang ở bãi (DateOut NULL); bộ chép theo DateOut không bao giờ thấy các dòng này.
        await CreateStageAsync(local, TosRawTables.CntrDetails, OpenStage, ct);
        await CopyAsync(local, TosRawQuery.OpenRows(TosRawTables.CntrDetails), OpenStage, ct);
        foreach (var table in TosRawTables.Catalogs)
        {
            await CreateStageAsync(local, table, Whole(table), ct);
            await CopyAsync(local, TosRawQuery.Whole(table), Whole(table), ct);
        }
        return staged;
    }

    /// <summary>
    /// Ghi bản chép từ bảng tạm, trong <paramref name="tx"/>. Trả <c>ShipKey</c> (chưa chuẩn hoá) của chuyến có dòng
    /// <c>VESSEL_SCHEDULE</c> hoặc <c>RORO_CARGO_DETAILS</c> đổi: kỳ ghi nhận của chúng phải tính lại dù không có tác nghiệp trong khoảng.
    /// </summary>
    public static async Task<IReadOnlyList<string>> ApplyAsync(SqlConnection local, SqlTransaction tx, StagedCopy staged, CancellationToken ct)
    {
        SqlParameter[] Range(TosRawTable? table = null)
        {
            var (rawFrom, rawTo) = table is null ? (staged.RawFrom, staged.RawTo) : staged.WindowOf(table);
            return
            [
                DateParameter("@rawFrom", rawFrom.ToDateTime(TimeOnly.MinValue)),
                DateParameter("@rawToExclusive", rawTo.AddDays(1).ToDateTime(TimeOnly.MinValue)),
                DateParameter("@from", staged.From.ToDateTime(TimeOnly.MinValue)),
                DateParameter("@toExclusive", staged.To.AddDays(1).ToDateTime(TimeOnly.MinValue)),
                DateParameter("@keepFrom", TosRules.FirstSyncFrom.ToDateTime(TimeOnly.MinValue)),
                DateParameter("@coverEndExclusive", staged.CoverEnd.AddDays(1).ToDateTime(TimeOnly.MinValue)),
            ];
        }

        // Bảng tác nghiệp trước: ngày tính lại của chi tiết hàng RoRo đổi đọc từ RORO_QUAYJOB đã ghi xong.
        foreach (var table in TosRawTables.Dated)
            await ExecAsync(local, tx, ApplyDatedSql(table, ExtraDaysOf(table)), Range(table), ct);

        // Ảnh chụp dòng đang mở thay hẳn ảnh cũ. Chạy sau bước theo DateOut: dòng TOS vừa đóng giữa 2 lần đọc đã được ghi theo DateOut thì
        // bỏ bản mở của nó (NOT EXISTS), để không có 2 dòng cùng khoá.
        var cntr = TosRawTables.CntrDetails;
        await ExecAsync(local, tx, $"""
            DELETE FROM {Raw}.[{cntr.Name}] WHERE [{cntr.BusinessDate}] IS NULL;
            INSERT INTO {Raw}.[{cntr.Name}] ({cntr.ColumnList})
            SELECT {cntr.ColumnList} FROM {OpenStage} AS o
            WHERE NOT EXISTS (SELECT 1 FROM {Raw}.[{cntr.Name}] AS r WHERE r.[{cntr.Key}] = o.[{cntr.Key}]);
            """, [], ct);

        var ships = new List<string>();
        foreach (var table in TosRawTables.Catalogs)
        {
            var diff = Diff(table);
            await ExecAsync(local, tx, $"""
                SELECT k.kb INTO {diff} FROM (
                    SELECT a.[{table.Key}] AS kb FROM (SELECT {BinColumns(table)} FROM {Whole(table)}
                                                      EXCEPT SELECT {BinColumns(table)} FROM {Raw}.[{table.Name}]) AS a
                    UNION
                    SELECT b.[{table.Key}] FROM (SELECT {BinColumns(table)} FROM {Raw}.[{table.Name}]
                                                EXCEPT SELECT {BinColumns(table)} FROM {Whole(table)}) AS b) AS k;
                """, [], ct);
            // Chuyến của bản cũ và bản mới của dòng đổi (đọc trước khi thay bản cũ). BLOCK (v1.19) không gắn chuyến nào.
            if (TosRawTables.ShipLinked.Contains(table))
            {
                ships.AddRange(await ReadStringsAsync(local, tx, $"""
                    SELECT t.[ShipKey] FROM {Raw}.[{table.Name}] AS t WHERE {Bin(table.Key, "t")} IN (SELECT kb FROM {diff})
                    UNION
                    SELECT f.[ShipKey] FROM {Whole(table)} AS f WHERE {Bin(table.Key, "f")} IN (SELECT kb FROM {diff});
                    """, ct));
            }
            if (table == TosRawTables.RoroCargo)
                await ExecAsync(local, tx, $"""
                    INSERT INTO {RoroDays} (Day)
                    SELECT DISTINCT CAST(rq.[Fdate] AS date) FROM {Raw}.[{TosRawTables.RoroQuayJob.Name}] AS rq
                    WHERE rq.[Fdate] IS NOT NULL AND (rq.[Fdate] < @from OR rq.[Fdate] >= @toExclusive) AND rq.[Fdate] < @coverEndExclusive
                      AND CAST(TRY_CAST(rq.[MASTER_ROWGUID] AS uniqueidentifier) AS varbinary(200)) IN (SELECT kb FROM {diff})
                      AND NOT EXISTS (SELECT 1 FROM {RoroDays} AS e WHERE e.Day = CAST(rq.[Fdate] AS date));
                    """, Range(), ct);
            await ExecAsync(local, tx, $"""
                DELETE FROM {Raw}.[{table.Name}] WHERE {Bin(table.Key)} IN (SELECT kb FROM {diff});
                INSERT INTO {Raw}.[{table.Name}] ({table.ColumnList})
                SELECT {table.ColumnList} FROM {Whole(table)} WHERE {Bin(table.Key)} IN (SELECT kb FROM {diff});
                """, [], ct);
        }

        await ExecAsync(local, tx, $"DELETE FROM {Raw}.[SyncWatermark];\n" + string.Join("\n", TosRawTables.Dated.Select((t, i) =>
                $"INSERT INTO {Raw}.[SyncWatermark] ([TableName], [UpdateTime]) VALUES (@t{i}, @now);"))
                + $"\nINSERT INTO {Raw}.[SyncWatermark] ([TableName], [UpdateTime]) VALUES (@copiedName, @copiedThrough);",
            [
                DateParameter("@now", staged.TosNow),
                DateParameter("@copiedThrough", staged.CopiedThrough.ToDateTime(TimeOnly.MinValue)),
                new SqlParameter("@copiedName", SqlDbType.NVarChar, 64) { Value = CopiedThroughMark },
                .. TosRawTables.Dated.Select((t, i) => new SqlParameter($"@t{i}", SqlDbType.NVarChar, 64) { Value = t.Name }),
            ],
            ct);
        return ships;
    }

    /// <summary>
    /// Bảng tác nghiệp: (a) bản chép của khoảng [rawFrom, rawTo] phải bằng đúng dòng vừa đọc; (b) ghi đè theo khoá các dòng sửa muộn, giữ mọi
    /// dòng có ngày từ FirstSyncFrom, không chặn trên theo <c>to</c>: chặn trên thì lần chạy tay có <c>to</c> cũ xoá bản cũ của dòng sửa muộn
    /// mà không ghi lại, rồi tính lại ngày đó thiếu dòng mãi (review C1). Chỉ xoá, ghi lại dòng khác nhau (so từng byte): khoảng 48 ngày có
    /// ~25.000 dòng QUAYJOB, ghi lại hết mất ~1 giây mỗi bảng trong transaction (đo 18/12), mà thường gần như không dòng nào đổi. Ngày cũ
    /// của dòng bị thay hay bị xoá và ngày mới của dòng sửa muộn, nếu ngoài [from, to] và không sau CoverEnd, vào bảng ngày tính lại.
    /// </summary>
    private static string ApplyDatedSql(TosRawTable t, string extraDays)
    {
        var (d, k, w, c, keys) = (t.BusinessDate, t.Key, Window(t), Changed(t), $"#K_{t.Name}");
        var inRange = $"[{d}] >= @rawFrom AND [{d}] < @rawToExclusive";
        var bin = BinColumns(t);
        // Bảng tạm #K tạo và dùng trong cùng 1 lô: lô có tham số chạy qua sp_executesql, bảng tạm tạo trong đó mất khi lô xong.
        // Dòng có ở cả #W và #C: TOS sửa nó giữa 2 lần đọc. #C đọc sau nên mới hơn; bỏ bản ở #W, không thì ghi 2 bản cùng khoá (review I1).
        return $"""
            DELETE FROM {w} WHERE [{k}] IN (SELECT [{k}] FROM {c});
            SELECT n.[{k}] INTO {keys} FROM (
                SELECT a.k AS [{k}] FROM (SELECT [{k}] AS k, {bin} FROM {w}
                                          EXCEPT SELECT [{k}], {bin} FROM {Raw}.[{t.Name}] WHERE {inRange}) AS a
                UNION SELECT b.k FROM (SELECT [{k}] AS k, {bin} FROM {Raw}.[{t.Name}] WHERE {inRange}
                                       EXCEPT SELECT [{k}], {bin} FROM {w}) AS b
                UNION SELECT [{k}] FROM {c}) AS n;
            INSERT INTO {extraDays} (Day)
            SELECT n.Day FROM (
                SELECT CAST(o.[{d}] AS date) AS Day FROM {Raw}.[{t.Name}] AS o JOIN {keys} AS x ON x.[{k}] = o.[{k}]
                WHERE o.[{d}] IS NOT NULL AND (o.[{d}] < @from OR o.[{d}] >= @toExclusive) AND o.[{d}] < @coverEndExclusive
                UNION
                SELECT CAST(x.[{d}] AS date) FROM {c} AS x
                WHERE x.[{d}] >= @keepFrom AND (x.[{d}] < @from OR x.[{d}] >= @toExclusive) AND x.[{d}] < @coverEndExclusive) AS n
            WHERE NOT EXISTS (SELECT 1 FROM {extraDays} AS e WHERE e.Day = n.Day);
            DELETE o FROM {Raw}.[{t.Name}] AS o JOIN {keys} AS x ON x.[{k}] = o.[{k}];
            INSERT INTO {Raw}.[{t.Name}] ({t.ColumnList})
            SELECT {t.ColumnList} FROM {w} WHERE [{k}] IN (SELECT [{k}] FROM {keys});
            INSERT INTO {Raw}.[{t.Name}] ({t.ColumnList})
            SELECT {t.ColumnList} FROM {c} WHERE [{d}] >= @keepFrom;
            DROP TABLE {keys};
            """;
    }

    private static string ExtraDaysOf(TosRawTable table) =>
        table == TosRawTables.QuayJob ? ContainerDays
        : table == TosRawTables.RoroQuayJob ? RoroDays
        : table == TosRawTables.GateMonitor ? GateDays
        : table == TosRawTables.CntrDetails ? DwellDays
        : throw new ArgumentOutOfRangeException(nameof(table), table.Name, "Không phải bảng tác nghiệp.");

    private static string Window(TosRawTable t) => $"#W_{t.Name}";
    private static string Changed(TosRawTable t) => $"#C_{t.Name}";
    private static string Whole(TosRawTable t) => $"#F_{t.Name}";
    private static string Diff(TosRawTable t) => $"#D_{t.Name}";

    /// <summary>(v1.19) Bảng tạm ảnh chụp cont đang mở của CNTR_DETAILS.</summary>
    private const string OpenStage = "#O_CNTR_DETAILS";

    /// <summary>
    /// So theo từng byte, không theo collation: cột chuỗi của TOS không phân biệt hoa thường nên so thường bỏ qua dòng chỉ đổi hoa thường
    /// (ví dụ ShipID), và bản chép sẽ giữ cách viết cũ mãi.
    /// </summary>
    private static string Bin(string column, string? alias = null, int bytes = 200) =>
        $"CAST({(alias is null ? "" : alias + ".")}[{column}] AS varbinary({bytes}))";

    /// <summary>So cả dòng: 8000 byte đủ cho cột chuỗi dài nhất (v1.19 <c>Manufacturer</c> nvarchar(2019)); 200 byte sẽ cắt mất phần sau.</summary>
    private static string BinColumns(TosRawTable t) => string.Join(", ", t.Columns.Select(c => $"{Bin(c, bytes: 8000)} AS [{c}]"));

    private static async Task CreateStageAsync(SqlConnection local, TosRawTable table, string stage, CancellationToken ct) =>
        await ExecAsync(local, null, $"SELECT TOP 0 {table.ColumnList} INTO {stage} FROM {Raw}.[{table.Name}];", [], ct);

    /// <summary>
    /// Đọc theo trang <see cref="PageSize"/> dòng, theo khoá tăng dần; mỗi trang đổ vào bảng tạm rồi mới đọc trang sau. Trang ít hơn
    /// <see cref="PageSize"/> dòng là trang cuối. Trang nằm trong bộ nhớ (vài MB) để lấy khoá dòng cuối làm mốc cho trang sau.
    /// </summary>
    private async Task CopyAsync(SqlConnection local, TosRawQuery query, string stage, CancellationToken ct)
    {
        object? after = null;
        while (true)
        {
            using var page = new DataTable();
            await using (var rows = await tos.ReadAsync(query with { Take = PageSize, AfterKey = after }, ct))
                page.Load(rows.Reader, LoadOption.OverwriteChanges);
            if (page.Rows.Count > 0)
            {
                using var bulk = new SqlBulkCopy(local) { DestinationTableName = stage, BulkCopyTimeout = TimeoutSeconds };
                foreach (var column in query.Table.Columns) bulk.ColumnMappings.Add(column, column);
                await bulk.WriteToServerAsync(page, ct);
            }
            if (page.Rows.Count < PageSize) return;
            after = page.Rows[^1][query.Table.Key];
            await Task.Delay(PagePause, ct);
        }
    }

    private static async Task<Dictionary<string, DateTime>> ReadMarksAsync(SqlConnection local, CancellationToken ct)
    {
        await using var command = local.CreateCommand();
        command.CommandText = $"SELECT [TableName], [UpdateTime] FROM {Raw}.[SyncWatermark];";
        command.CommandTimeout = TimeoutSeconds;
        var marks = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) marks[reader.GetString(0)] = reader.GetDateTime(1);
        return marks;
    }

    private static async Task<List<string>> ReadStringsAsync(SqlConnection local, SqlTransaction tx, string sql, CancellationToken ct)
    {
        await using var command = new SqlCommand(sql, local, tx) { CommandTimeout = TimeoutSeconds };
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) if (!reader.IsDBNull(0)) values.Add(reader.GetString(0));
        return values;
    }

    internal static async Task ExecAsync(SqlConnection local, SqlTransaction? tx, string sql, SqlParameter[] parameters, CancellationToken ct)
    {
        await using var command = new SqlCommand(sql, local, tx) { CommandTimeout = TimeoutSeconds };
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync(ct);
    }

    internal static SqlParameter DateParameter(string name, DateTime value) => new(name, SqlDbType.DateTime) { Value = value };
}
