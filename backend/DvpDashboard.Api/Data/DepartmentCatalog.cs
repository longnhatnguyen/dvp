using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Data;

/// <summary>Phòng/đội. Mã dùng để phân quyền "chỉ phòng mình"; tên chỉ để hiển thị.</summary>
public sealed record Department(string Code, string Name);

/// <summary>
/// Danh mục phòng ban (contract mục 3): danh mục cố định cho tài khoản và phạm vi <c>tab:workforce:own</c>, không phải số liệu.
/// Seed vào bảng khi khởi động nếu thiếu mã nào; không xoá, không sửa tên đã có (admin có thể đã dựa vào tên đó).
/// Singleton, nạp 1 lần lúc khởi động (<see cref="LoadAsync"/>).
/// </summary>
public sealed class DepartmentCatalog(IDbContextFactory<PortDbContext> factory)
{
    /// <summary>
    /// Danh mục gốc. Mã phải khớp tài khoản demo (contract mục 9) và mọi <c>DepartmentCode</c> đã lưu ở bảng tài khoản:
    /// đổi hay bỏ một mã ở đây thì tài khoản đang mang mã đó mất phòng ban khi sửa (UserAdmin kiểm mã theo danh mục này).
    /// </summary>
    public static readonly IReadOnlyList<Department> Seed =
    [
        new("KTCT", "Khai thác cầu tàu"), new("KTB", "Khai thác bãi"), new("CG", "Cơ giới"), new("TVCT", "Thương vụ – Chứng từ"),
        new("KTVT", "Kỹ thuật – Vật tư"), new("ANC", "An ninh – Cổng"), new("TCKT", "Tài chính – Kế toán"), new("HCNS", "Hành chính – Nhân sự"),
    ];

    private IReadOnlyList<Department>? _departments;

    public IReadOnlyList<Department> Departments =>
        _departments ?? throw new InvalidOperationException("Chưa nạp danh mục phòng ban (PortDatabase.InitializeAsync).");

    public string NameOf(string code) => Departments.FirstOrDefault(d => d.Code == code)?.Name ?? code;

    /// <summary>Thêm mã còn thiếu theo thứ tự <see cref="Seed"/>. Chạy lại không sinh trùng.</summary>
    public static async Task SeedAsync(PortDbContext db, CancellationToken ct = default)
    {
        var existing = await db.Departments.Select(d => d.Code).ToListAsync(ct);
        var nextId = await db.Departments.MaxAsync(d => (long?)EF.Property<long>(d, PortDbContext.IdColumn), ct) ?? 0;
        var added = false;
        foreach (var department in Seed.Where(d => !existing.Contains(d.Code)))
        {
            db.Add(department).Property(PortDbContext.IdColumn).CurrentValue = ++nextId;
            added = true;
        }
        if (added) await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        _departments = await db.Departments.OrderBy(d => EF.Property<long>(d, PortDbContext.IdColumn)).ToListAsync(ct);
    }
}
