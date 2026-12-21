using DvpDashboard.Api.Modules.Ingestion.Data;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Ingestion.Public;

/// <summary>
/// Phòng/đội. Mã dùng để phân quyền "chỉ phòng mình", không đổi sau khi tạo; tên chỉ để hiển thị. (v1.16) <see cref="Active"/> = false:
/// ngừng dùng, không gán được cho tài khoản mới, người đang thuộc phòng giữ nguyên. Không xoá phòng.
/// </summary>
public sealed record Department(string Code, string Name)
{
    public bool Active { get; set; } = true;

    /// <summary>Thứ tự hiển thị (rồi tới mã). Phòng thêm sau xếp cuối.</summary>
    public int SortOrder { get; set; }
}

/// <summary>
/// Danh mục phòng ban (contract mục 3, v1.16 mục 18.3) cho tài khoản và phạm vi <c>hr.scope.own</c>, không phải số liệu.
/// Seed 8 mã gốc vào bảng khi khởi động nếu thiếu mã nào; không xoá, không sửa tên hay trạng thái đã có (admin có thể đã sửa).
/// Singleton: nạp lúc khởi động (<see cref="LoadAsync"/>) và nạp lại sau mỗi lần quản trị thêm/sửa phòng (API chạy 1 instance).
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

    /// <summary>Phòng có trong danh mục (kể cả đã ngừng dùng); so mã đúng từng ký tự.</summary>
    public Department? Find(string code) => Departments.FirstOrDefault(d => d.Code == code);

    /// <summary>Thêm mã còn thiếu theo thứ tự <see cref="Seed"/>, đang dùng, xếp sau cùng. Chạy lại không sinh trùng.</summary>
    public static async Task SeedAsync(PortDbContext db, CancellationToken ct = default)
    {
        var existing = await db.Departments.Select(d => d.Code).ToListAsync(ct);
        var nextId = await db.Departments.MaxAsync(d => (long?)EF.Property<long>(d, PortDbContext.IdColumn), ct) ?? 0;
        var nextOrder = await db.Departments.MaxAsync(d => (int?)d.SortOrder, ct) ?? 0;
        var added = false;
        foreach (var seed in Seed.Where(d => !existing.Contains(d.Code)))
        {
            // Bản sao: Seed là danh mục tĩnh dùng chung, không để EF gắn hay sửa chính phần tử của nó.
            var department = seed with { Active = true, SortOrder = ++nextOrder };
            db.Add(department).Property(PortDbContext.IdColumn).CurrentValue = ++nextId;
            added = true;
        }
        if (added) await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        _departments = await db.Departments.OrderBy(d => d.SortOrder).ThenBy(d => d.Code).ToListAsync(ct);
    }
}
