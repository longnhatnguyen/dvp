using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Org;

/// <summary>
/// Phòng ban nằm ở DB số liệu cảng (schema port), tài khoản ở schema auth: không chung transaction, không dùng được AdminWriteLock.
/// Ghi tuần tự trong tiến trình (API chạy 1 instance, như <see cref="AccountLocks"/>) để kiểm trùng mã/tên rồi ghi không bị chen ngang;
/// chỉ mục unique của mã vẫn chặn trùng mã nếu có tiến trình thứ hai. Sau mỗi lần ghi nạp lại <see cref="DepartmentCatalog"/>.
/// </summary>
internal static class DepartmentWrites
{
    public static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task<Dictionary<string, int>> UserCountsAsync(AuthDbContext db, CancellationToken ct) =>
        await db.Users.Where(u => u.DepartmentCode != null)
            .GroupBy(u => u.DepartmentCode!)
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Code, x => x.Count, StringComparer.OrdinalIgnoreCase, ct);
}

/// <summary>Mọi phòng (cả phòng ngừng dùng) theo thứ tự hiển thị, kèm số tài khoản (gồm tài khoản bị khoá).</summary>
public sealed record ListDepartmentsQuery : IQuery<List<CatalogItemDto>>;

public sealed class ListDepartmentsHandler(DepartmentCatalog data, AuthDbContext db) : IQueryHandler<ListDepartmentsQuery, List<CatalogItemDto>>
{
    public async ValueTask<List<CatalogItemDto>> Handle(ListDepartmentsQuery query, CancellationToken cancellationToken)
    {
        var counts = await DepartmentWrites.UserCountsAsync(db, cancellationToken);
        return data.Departments.Select(d => new CatalogItemDto(d.Code, d.Name, d.Active, counts.GetValueOrDefault(d.Code))).ToList();
    }
}

public sealed record CreateDepartmentCommand(CatalogCreateRequest? Body, AdminActor Actor) : ICommand<Result<CatalogItemDto>>;

public sealed class CreateDepartmentHandler(IDbContextFactory<PortDbContext> factory, DepartmentCatalog data, AuditLog audit)
    : ICommandHandler<CreateDepartmentCommand, Result<CatalogItemDto>>
{
    public async ValueTask<Result<CatalogItemDto>> Handle(CreateDepartmentCommand command, CancellationToken cancellationToken)
    {
        var validated = OrgAdmin.ValidateCreate(command.Body);
        if (validated.Error is { } invalid) return invalid;
        var (code, name) = validated.Value;

        await DepartmentWrites.Gate.WaitAsync(cancellationToken);
        try
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var all = await db.Departments.ToListAsync(cancellationToken);
            if (all.Any(d => string.Equals(d.Code, code, StringComparison.OrdinalIgnoreCase))) return CodeTaken(code);
            if (all.Any(d => InputText.Key(d.Name) == InputText.Key(name))) return OrgAdmin.NameTaken(name);

            var nextId = await db.Departments.MaxAsync(d => (long?)EF.Property<long>(d, PortDbContext.IdColumn), cancellationToken) ?? 0;
            var department = new Department(code, name) { Active = true, SortOrder = (all.Count == 0 ? 0 : all.Max(d => d.SortOrder)) + 1 };
            db.Add(department).Property(PortDbContext.IdColumn).CurrentValue = nextId + 1;
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException e) when (DbErrors.IsUniqueViolation(e, "IX_Departments_Code"))
            {
                return CodeTaken(code);
            }
            await data.LoadAsync(cancellationToken);
        }
        finally
        {
            DepartmentWrites.Gate.Release();
        }

        await audit.WriteAsync(command.Actor.Ip, "department.create", command.Actor.UserName, $"Thêm phòng ban {code}: '{name}'.");
        return new CatalogItemDto(code, name, true, 0);
    }

    private static ApiError CodeTaken(string code) => ApiError.Conflict("department_code_taken", $"Mã phòng ban '{code}' đã có.");
}

public sealed record UpdateDepartmentCommand(string Code, CatalogUpdateRequest? Body, AdminActor Actor) : ICommand<Result<CatalogItemDto>>;

public sealed class UpdateDepartmentHandler(IDbContextFactory<PortDbContext> factory, DepartmentCatalog data, AuthDbContext authDb, AuditLog audit)
    : ICommandHandler<UpdateDepartmentCommand, Result<CatalogItemDto>>
{
    public async ValueTask<Result<CatalogItemDto>> Handle(UpdateDepartmentCommand command, CancellationToken cancellationToken)
    {
        var code = OrgCatalogRules.RouteCode(command.Code);
        string detail;
        string name;
        bool active;
        await DepartmentWrites.Gate.WaitAsync(cancellationToken);
        try
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var all = await db.Departments.ToListAsync(cancellationToken);
            if (all.FirstOrDefault(d => d.Code == code) is not { } current) return ApiError.NotFound("Không tìm thấy phòng ban.");
            var validated = OrgAdmin.ValidateUpdate(command.Body);
            if (validated.Error is { } invalid) return invalid;
            (name, active) = validated.Value;
            var key = InputText.Key(name);
            if (all.Any(d => d.Code != code && InputText.Key(d.Name) == key)) return OrgAdmin.NameTaken(name);

            await db.Departments.Where(d => d.Code == code)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Name, name).SetProperty(d => d.Active, active), cancellationToken);
            await data.LoadAsync(cancellationToken);
            detail = OrgAdmin.Changes(current.Name, current.Active, name, active);
        }
        finally
        {
            DepartmentWrites.Gate.Release();
        }

        await audit.WriteAsync(command.Actor.Ip, "department.update", command.Actor.UserName, $"Sửa phòng ban {code}: {detail}.");
        var counts = await DepartmentWrites.UserCountsAsync(authDb, cancellationToken);
        return new CatalogItemDto(code, name, active, counts.GetValueOrDefault(code));
    }
}
