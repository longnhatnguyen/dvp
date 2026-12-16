using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static DvpDashboard.Api.Auth.Permissions;

namespace DvpDashboard.Api.Auth;

/// <summary>
/// Chạy khi khởi động: migrate DB rồi seed. Chạy lại nhiều lần không sinh trùng.
/// Repo không chứa mật khẩu nào: mật khẩu lấy từ cấu hình, thiếu thì sinh ngẫu nhiên (chỉ ở Development) và ghi ra file đã gitignore.
/// </summary>
public static class AuthSeeder
{
    public const string AdminUserName = "admin";
    private const string SystemRoleName = "Quản trị hệ thống";

    private sealed record SampleRole(string Name, string Description, string[] Permissions, bool IsSystem = false);

    private sealed record DemoAccount(string UserName, string FullName, string? DepartmentCode, string[] Roles);

    /// <summary>Vai trò mẫu (contract mục 4). Admin sửa được quyền của chúng trên giao diện.</summary>
    private static readonly SampleRole[] SampleRoles =
    [
        new(SystemRoleName, "Quản lý tài khoản, vai trò và xem nhật ký. Không xem số liệu.", [AdminUsers, AdminRoles, AdminAudit], IsSystem: true),
        new("Ban Giám đốc", "Xem mọi màn số liệu, lương của mọi phòng.", [Throughput, Operations, Finance, WorkforceAll]),
        new("Khai thác", "Sản lượng và hiệu suất khai thác.", [Throughput, Operations]),
        new("Kỹ thuật – Cơ giới", "Hiệu suất khai thác.", [Operations]),
        new("Tài chính – Kế toán", "Màn Tài chính.", [Finance]),
        new("Nhân sự", "Nhân sự & Lương của mọi phòng.", [WorkforceAll]),
        new("Trưởng đơn vị", "Nhân sự & Lương của phòng mình.", [WorkforceOwn]),
    ];

    /// <summary>Tài khoản demo (contract mục 9), chỉ seed ở Development hoặc khi bật Seed:DemoUsers.</summary>
    private static readonly DemoAccount[] DemoAccounts =
    [
        new("bgd", "Ban Giám đốc", null, ["Ban Giám đốc"]),
        new("tp.khaithac", "Trưởng phòng Khai thác cầu tàu", "KTCT", ["Khai thác", "Trưởng đơn vị"]),
        new("tp.kythuat", "Trưởng phòng Kỹ thuật – Vật tư", "KTVT", ["Kỹ thuật – Cơ giới", "Trưởng đơn vị"]),
        new("tp.taichinh", "Trưởng phòng Tài chính – Kế toán", "TCKT", ["Tài chính – Kế toán", "Trưởng đơn vị"]),
        new("nhansu", "Chuyên viên Nhân sự", "HCNS", ["Nhân sự"]),
    ];

    public static async Task InitializeAsync(WebApplication app)
    {
        var paths = app.Services.GetRequiredService<AppPaths>();
        Directory.CreateDirectory(paths.DataDirectory);

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AuthDbContext>();
        if (Path.GetDirectoryName(db.Database.GetDbConnection().DataSource) is { Length: > 0 } dbDirectory)
            Directory.CreateDirectory(dbDirectory);
        await db.Database.MigrateAsync();

        var generated = await SeedAsync(services, db, app.Environment, app.Configuration);
        if (generated.Count > 0)
        {
            await WriteDemoAccountsAsync(paths.DemoAccountsFile, generated);
            app.Logger.LogInformation("Đã tạo {Count} tài khoản với mật khẩu ngẫu nhiên. Mật khẩu ở {File}.", generated.Count, paths.DemoAccountsFile);
        }
    }

    private static async Task<List<(string UserName, string Password)>> SeedAsync(
        IServiceProvider services, AuthDbContext db, IHostEnvironment env, IConfiguration config)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var roles = services.GetRequiredService<RoleManager<AppRole>>();
        var isDevelopment = env.IsDevelopment();
        var adminPassword = NullIfBlank(config["Seed:AdminPassword"]);
        var demoPassword = NullIfBlank(config["Seed:DemoPassword"]);
        var generated = new List<(string UserName, string Password)>();

        string NewPassword(string userName)
        {
            var password = PasswordGenerator.Generate();
            generated.Add((userName, password));
            return password;
        }

        await using var tx = await db.Database.BeginTransactionAsync();

        // Vai trò mẫu chỉ seed khi DB chưa có vai trò nào. Seed "theo tên" sẽ làm vai trò admin đã xoá hoặc đổi tên tự sống lại.
        if (!await db.Roles.AnyAsync())
        {
            foreach (var sample in SampleRoles)
            {
                var role = new AppRole { Name = sample.Name, Description = sample.Description, IsSystem = sample.IsSystem };
                Ensure(await roles.CreateAsync(role), $"vai trò '{sample.Name}'");
                db.RoleClaims.AddRange(sample.Permissions.Select(p =>
                    new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = AppClaims.Permission, ClaimValue = p }));
            }
            await db.SaveChangesAsync();
        }

        // DB tạo trước khi có concurrencyStamp cho vai trò: điền stamp cho các vai trò còn trống.
        foreach (var role in await db.Roles.Where(r => r.ConcurrencyStamp == null).ToListAsync())
            role.ConcurrencyStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync();

        // Ngoài Development, mọi tài khoản seed phải đổi mật khẩu ngay lần đăng nhập đầu (contract mục 9).
        var mustChangePassword = !isDevelopment;

        if (await users.FindByNameAsync(AdminUserName) is null)
        {
            var password = adminPassword ?? (isDevelopment ? demoPassword ?? NewPassword(AdminUserName) : null);
            if (password is not null)
            {
                var admin = new AppUser { UserName = AdminUserName, FullName = "Quản trị hệ thống", MustChangePassword = mustChangePassword };
                await CreateUserAsync(users, roles, admin, password, [SystemRoleName]);
            }
            else if (!await db.Users.AnyAsync())
            {
                throw new InvalidOperationException(
                    "Chưa có tài khoản nào. Đặt biến môi trường Seed__AdminPassword (≥ 10 ký tự, có chữ và số) để tạo tài khoản admin lần đầu.");
            }
        }

        if (isDevelopment || config.GetValue<bool>("Seed:DemoUsers"))
        {
            foreach (var demo in DemoAccounts)
            {
                if (await users.FindByNameAsync(demo.UserName) is not null) continue;
                var user = new AppUser
                {
                    UserName = demo.UserName, FullName = demo.FullName, DepartmentCode = demo.DepartmentCode, MustChangePassword = mustChangePassword,
                };
                await CreateUserAsync(users, roles, user, demoPassword ?? NewPassword(demo.UserName), demo.Roles);
            }
        }

        await tx.CommitAsync();
        return generated;
    }

    private static async Task CreateUserAsync(UserManager<AppUser> users, RoleManager<AppRole> roles, AppUser user, string password, string[] roleNames)
    {
        Ensure(await users.CreateAsync(user, password), $"tài khoản '{user.UserName}'");
        // Vai trò mẫu có thể đã bị admin xoá hoặc đổi tên: chỉ gán những vai trò còn tồn tại.
        var existing = new List<string>();
        foreach (var name in roleNames)
            if (await roles.RoleExistsAsync(name)) existing.Add(name);
        if (existing.Count > 0) Ensure(await users.AddToRolesAsync(user, existing), $"vai trò của '{user.UserName}'");
    }

    private static void Ensure(IdentityResult result, string what)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"Không tạo được {what}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
    }

    /// <summary>Gộp với nội dung cũ: chỉ cập nhật dòng của tài khoản vừa tạo.</summary>
    private static async Task WriteDemoAccountsAsync(string path, List<(string UserName, string Password)> generated)
    {
        var accounts = new Dictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(path))
        {
            foreach (var line in await File.ReadAllLinesAsync(path))
            {
                if (line.StartsWith('#') || line.Split('\t', 2) is not [var name, var password]) continue;
                accounts[name] = password;
            }
        }
        foreach (var (userName, password) in generated) accounts[userName] = password;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllLinesAsync(path,
        [
            "# Mật khẩu tài khoản sinh ngẫu nhiên khi seed. Chỉ dùng khi phát triển. Không commit, không gửi đi.",
            "# Mỗi dòng: tên đăng nhập<TAB>mật khẩu",
            .. accounts.Select(a => $"{a.Key}\t{a.Value}"),
        ]);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
