using System.Data;
using Microsoft.Data.SqlClient;

namespace DvpDashboard.Api.Modules.Ingestion.Tos;

/// <summary>
/// Đọc TOS bằng ADO.NET. TOS là hệ thống đang chạy và login hiện có quyền ghi, nên ở đây tự giới hạn:
/// chỉ câu SELECT cột thô sinh từ <see cref="TosRawTables"/>, tham số hoá; <c>READ UNCOMMITTED</c> để không giữ khoá trên bảng của TOS;
/// không bảng tạm, không view, không proc, không linked server, không GROUP BY hay JOIN (contract v1.14 mục 12.1).
/// Chuỗi kết nối ở <c>ConnectionStrings:Tos</c> (User Secrets khi phát triển), không nằm trong repo.
/// </summary>
public sealed class SqlTosSource(IConfiguration config) : ITosSource
{
    public const string ConnectionName = "Tos";

    /// <summary>
    /// TOS không có chỉ mục theo ngày nghiệp vụ hay <c>update_time</c> nên mỗi câu quét cả bảng. Đo 18/12/2026: cả khoảng 12/2024–12/2026 của
    /// QUAYJOB (521.639 dòng) dưới 1 giây; CNTR_DETAILS (539.146 dòng) dưới 1 giây.
    /// </summary>
    private const int CommandTimeoutSeconds = 300;

    private const string ReadUncommitted = "SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;\n";

    public async Task<DateTime> NowAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(ConnectionString());
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT GETDATE();";
        command.CommandTimeout = CommandTimeoutSeconds;
        return (DateTime)(await command.ExecuteScalarAsync(ct))!;
    }

    public async Task<TosRows> ReadAsync(TosRawQuery query, CancellationToken ct)
    {
        var table = query.Table;
        if ((query.From is not null || query.ToExclusive is not null || query.Open) && table.BusinessDate is null)
            throw new InvalidOperationException($"Bảng {table.Name} không có ngày nghiệp vụ.");
        // Tên bảng, tên cột là hằng trong TosRawTables, không lấy từ đầu vào ngoài; giá trị lọc đi qua tham số.
        var where = new List<string>();
        var connection = new SqlConnection(ConnectionString());
        try
        {
            await connection.OpenAsync(ct);
            var command = connection.CreateCommand();
            command.CommandTimeout = CommandTimeoutSeconds;
            if (query.From is { } from)
            {
                where.Add($"[{table.BusinessDate}] >= @from");
                command.Parameters.Add(new SqlParameter("@from", SqlDbType.DateTime) { Value = from });
            }
            if (query.ToExclusive is { } toExclusive)
            {
                where.Add($"[{table.BusinessDate}] < @toExclusive");
                command.Parameters.Add(new SqlParameter("@toExclusive", SqlDbType.DateTime) { Value = toExclusive });
            }
            if (query.Open) where.Add($"[{table.BusinessDate}] IS NULL");
            if (query.ChangedAfter is { } after)
            {
                where.Add($"[{TosRawTables.UpdateTime}] > @changedAfter");
                command.Parameters.Add(new SqlParameter("@changedAfter", SqlDbType.DateTime) { Value = after });
            }
            // Trang (v1.17): khoá của 6 bảng trên TOS đều NOT NULL, duy nhất, có chỉ mục (kiểm 21/12/2026), nên "khoá > dòng cuối trang
            // trước, ORDER BY khoá" không bỏ sót, không lặp dòng. Giá trị khoá lấy từ chính reader của TOS nên cùng kiểu, cùng collation.
            if (query.AfterKey is { } afterKey)
            {
                where.Add($"[{table.Key}] > @afterKey");
                command.Parameters.Add(new SqlParameter("@afterKey", afterKey));
            }
            var top = "";
            if (query.Take is { } take)
            {
                top = "TOP (@take) ";
                command.Parameters.Add(new SqlParameter("@take", SqlDbType.Int) { Value = take });
            }
            command.CommandText = ReadUncommitted + $"SELECT {top}{table.ColumnList} FROM dbo.[{table.Name}]"
                + (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "")
                + (query.Take is null ? "" : $" ORDER BY [{table.Key}]") + ";";
            var reader = await command.ExecuteReaderAsync(ct);
            return new TosRows(reader, command, connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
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
}

/// <summary>Thiếu chuỗi kết nối TOS. Kiểu riêng để lịch sử đồng bộ ghi được lỗi an toàn mà không phải đọc message.</summary>
public sealed class TosNotConfiguredException(string message) : InvalidOperationException(message);
