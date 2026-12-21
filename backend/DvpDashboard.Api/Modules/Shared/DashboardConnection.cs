
namespace DvpDashboard.Api.Modules.Shared;

/// <summary>
/// Chuỗi kết nối SQL Server chung cho DB tài khoản (schema <c>auth</c>) và số liệu cảng (schema <c>port</c>).
/// Development lấy từ appsettings.Development.json (Windows auth, không mật khẩu); môi trường khác bắt buộc cấu hình
/// <c>ConnectionStrings__Dashboard</c> (biến môi trường hoặc kho bí mật), thiếu thì dừng ngay lúc khởi động.
/// </summary>
public static class DashboardConnection
{
    public const string Name = "Dashboard";

    public static string Get(IConfiguration config) =>
        config.GetConnectionString(Name) is { } value && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException(
                $"Thiếu chuỗi kết nối ConnectionStrings:{Name}. Đặt biến môi trường ConnectionStrings__{Name} (SQL Server).");
}
