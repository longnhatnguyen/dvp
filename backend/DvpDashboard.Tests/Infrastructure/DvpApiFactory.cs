using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// API thật chạy trên TestServer, không mở cổng. Mỗi instance có thư mục tạm riêng (khoá Data Protection, file mật khẩu
/// nếu có), DB SQL Server riêng (<see cref="TestDatabase"/>) và mật khẩu demo sinh ngẫu nhiên, nên không ghi gì vào thư mục project.
/// </summary>
public class DvpApiFactory : WebApplicationFactory<Program>
{
    private readonly bool _ownsDirectory;

    public DvpApiFactory() : this(TestPaths.NewDirectory(), TestDatabase.NewName(), Secrets.NewPassword(), ownsDirectory: true) { }

    /// <summary>Dùng chung thư mục và DB giữa nhiều lần khởi động (test khởi động lại trên cùng DB). Người gọi tự xoá.</summary>
    internal DvpApiFactory(string rootDirectory, string databaseName, string demoPassword, bool ownsDirectory = false)
    {
        RootDirectory = rootDirectory;
        DatabaseName = databaseName;
        DemoPassword = demoPassword;
        _ownsDirectory = ownsDirectory;
    }

    public string RootDirectory { get; }
    public string DatabaseName { get; }
    public string DemoPassword { get; }
    public string? AdminPassword { get; init; }
    public string Environment { get; init; } = "Development";
    public bool SeedDemoUsers { get; init; } = true;

    /// <summary>Contract mục 2: claims làm mới ≤ 60 giây. Test đổi quyền đặt 0.</summary>
    public int ClaimsRefreshSeconds { get; init; } = 60;

    /// <summary>TestServer dồn mọi request vào một IP, nên mặc định nâng cao; chỉ test 429 hạ xuống.</summary>
    public int LoginPerMinute { get; init; } = 10_000;

    /// <summary>Hạn mức gọi dashboard và meta theo người dùng (contract mục 1). Nâng cao, trừ test 429 theo người dùng.</summary>
    public int ApiPerMinute { get; init; } = 10_000;

    /// <summary>Cấu hình thêm (vd mảng <c>ApiKeys</c>, contract v1.18 mục 19), đặt sau các cấu hình mặc định ở trên.</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting đi vào host qua tham số dòng lệnh, nên Program.cs đọc được ngay từ lúc tạo builder.
        builder.UseEnvironment(Environment);
        builder.UseContentRoot(RootDirectory);
        builder.UseSetting("AppData:Path", RootDirectory);
        builder.UseSetting("ConnectionStrings:Dashboard", TestDatabase.ConnectionString(DatabaseName));
        // Môi trường Development nạp user-secrets của API, nơi có chuỗi kết nối TOS thật. Đè bằng chuỗi rỗng: test không bao giờ
        // chạm TOS thật (đồng bộ trong test dùng TosSyncFactory với TOS giả).
        builder.UseSetting("ConnectionStrings:Tos", "");
        // Lịch đồng bộ tự động không tự chạy trong test: test lịch gọi SyncScheduler.TickAsync với đồng hồ giả.
        builder.UseSetting("SyncScheduler:Enabled", "false");
        builder.UseSetting("Seed:DemoPassword", DemoPassword);
        if (AdminPassword is not null) builder.UseSetting("Seed:AdminPassword", AdminPassword);
        if (SeedDemoUsers) builder.UseSetting("Seed:DemoUsers", "true");
        builder.UseSetting("Auth:ClaimsRefreshSeconds", ClaimsRefreshSeconds.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimit:LoginPerMinute", LoginPerMinute.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimit:ApiPerMinute", ApiPerMinute.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        foreach (var (key, value) in Settings) builder.UseSetting(key, value);
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ClientIpStartupFilter>());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_ownsDirectory)
        {
            TestPaths.TryDelete(RootDirectory);
            await TestDatabase.DropAsync(DatabaseName);
        }
        GC.SuppressFinalize(this);
    }
}

/// <summary>Contract mục 2: đổi quyền có hiệu lực trong ≤ 1 phút. Đặt 0 để kiểm ngay trong test.</summary>
public sealed class FastClaimsRefreshFactory : DvpApiFactory
{
    public FastClaimsRefreshFactory() => ClaimsRefreshSeconds = 0;
}

/// <summary>Hạn mức đăng nhập thấp cho test 429.</summary>
public sealed class StrictRateLimitFactory : DvpApiFactory
{
    public const int Limit = 3;
    public StrictRateLimitFactory() => LoginPerMinute = Limit;
}

/// <summary>Hạn mức dashboard theo người dùng thấp cho test 429 (contract mục 1).</summary>
public sealed class StrictApiRateLimitFactory : DvpApiFactory
{
    public const int Limit = 5;
    public StrictApiRateLimitFactory() => ApiPerMinute = Limit;
}

/// <summary>
/// TestServer không có IP client như Kestrel. Gán IP (mặc định 127.0.0.1, hoặc theo header của test) để giới hạn
/// đăng nhập và nhật ký chạy như với kết nối thật.
/// </summary>
public sealed class ClientIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress =
                context.Request.Headers.TryGetValue(Header, out var raw) && IPAddress.TryParse(raw.ToString(), out var ip)
                    ? ip
                    : context.Connection.RemoteIpAddress ?? IPAddress.Loopback;
            return nextMiddleware(context);
        });
        next(app);
    };
}

public static class TestPaths
{
    public static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "dvp-dashboard-tests", Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(path);
        return path;
    }

    public static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

public static class Secrets
{
    /// <summary>Đủ luật mật khẩu (≥ 6 ký tự, có chữ hoa và ký tự đặc biệt), khác nhau ở mỗi lần chạy.</summary>
    public static string NewPassword() => "Kt" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)) + "9x!";
}
