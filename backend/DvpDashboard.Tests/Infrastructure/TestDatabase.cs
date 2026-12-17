using Microsoft.Data.SqlClient;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// Mỗi API test (hoặc lớp test) dùng 1 DB SQL Server riêng, tên ngẫu nhiên, xoá khi xong. Test chạy trên đúng engine thật
/// vì ngữ nghĩa khoá và transaction khác giữa các engine. Máy chủ lấy từ biến môi trường <see cref="ServerVariable"/>,
/// mặc định SQL Express cục bộ bằng Windows auth. DB sót lại do test bị ngắt giữa chừng mang tiền tố <see cref="Prefix"/>.
/// </summary>
public static class TestDatabase
{
    public const string ServerVariable = "DVP_TEST_SQLSERVER";
    public const string Prefix = "DvpTest_";

    private static string Server =>
        Environment.GetEnvironmentVariable(ServerVariable) is { Length: > 0 } value
            ? value
            : @"Server=.\SQLEXPRESS;Trusted_Connection=True;TrustServerCertificate=True;";

    public static string NewName() => Prefix + Guid.NewGuid().ToString("N")[..16];

    public static string ConnectionString(string database) =>
        new SqlConnectionStringBuilder(Server) { InitialCatalog = database }.ConnectionString;

    /// <summary>Đóng mọi kết nối còn trong pool rồi xoá DB. Không ném lỗi: dọn dẹp không được làm đỏ test.</summary>
    public static async Task DropAsync(string database)
    {
        try
        {
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(ConnectionString("master"));
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            // Tên DB do NewName sinh (chữ, số, gạch dưới), không lấy từ đầu vào ngoài.
            command.CommandText = $"""
                IF DB_ID(N'{database}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END
                """;
            await command.ExecuteNonQueryAsync();
        }
        catch (SqlException) { }
    }
}
