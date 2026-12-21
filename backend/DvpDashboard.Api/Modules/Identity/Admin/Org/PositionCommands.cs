using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Org;

/// <summary>
/// Chức vụ (contract v1.16 mục 18.4), bảng <c>auth.Positions</c>: cùng luật với phòng ban. Ghi qua <see cref="AdminWriteLock"/> như mọi thao tác
/// quản trị ở DB auth (kiểm trùng rồi ghi không bị chen ngang). Chức vụ không mang quyền.
/// </summary>
internal static class PositionQueries
{
    public static async Task<Dictionary<string, int>> UserCountsAsync(AuthDbContext db, CancellationToken ct) =>
        await db.Users.Where(u => u.PositionCode != null)
            .GroupBy(u => u.PositionCode!)
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Code, x => x.Count, StringComparer.OrdinalIgnoreCase, ct);

    public static ApiError CodeTaken(string code) => ApiError.Conflict("position_code_taken", $"Mã chức vụ '{code}' đã có.");
}

/// <summary>Mọi chức vụ (cả chức vụ ngừng dùng) theo thứ tự hiển thị, kèm số tài khoản (gồm tài khoản bị khoá).</summary>
public sealed record ListPositionsQuery : IQuery<List<CatalogItemDto>>;

public sealed class ListPositionsHandler(AuthDbContext db) : IQueryHandler<ListPositionsQuery, List<CatalogItemDto>>
{
    public async ValueTask<List<CatalogItemDto>> Handle(ListPositionsQuery query, CancellationToken cancellationToken)
    {
        var positions = await db.Positions.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Code).ToListAsync(cancellationToken);
        var counts = await PositionQueries.UserCountsAsync(db, cancellationToken);
        return positions.Select(p => new CatalogItemDto(p.Code, p.Name, p.Active, counts.GetValueOrDefault(p.Code))).ToList();
    }
}

public sealed record CreatePositionCommand(CatalogCreateRequest? Body, AdminActor Actor) : ICommand<Result<CatalogItemDto>>;

public sealed class CreatePositionHandler(AuthDbContext db, AuditLog audit) : ICommandHandler<CreatePositionCommand, Result<CatalogItemDto>>
{
    public async ValueTask<Result<CatalogItemDto>> Handle(CreatePositionCommand command, CancellationToken cancellationToken)
    {
        var validated = OrgAdmin.ValidateCreate(command.Body);
        if (validated.Error is { } invalid) return invalid;
        var (code, name) = validated.Value;

        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var all = await db.Positions.AsNoTracking().ToListAsync(cancellationToken);
            if (all.Any(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase))) return PositionQueries.CodeTaken(code);
            if (all.Any(p => InputText.Key(p.Name) == InputText.Key(name))) return OrgAdmin.NameTaken(name);
            db.Positions.Add(new Position { Code = code, Name = name, Active = true, SortOrder = (all.Count == 0 ? 0 : all.Max(p => p.SortOrder)) + 1 });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException e) when (DbErrors.IsUniqueViolation(e, "PK_Positions"))
            {
                return PositionQueries.CodeTaken(code);
            }
            await tx.CommitAsync(cancellationToken);
        }

        await audit.WriteAsync(command.Actor.Ip, "position.create", command.Actor.UserName, $"Thêm chức vụ {code}: '{name}'.");
        return new CatalogItemDto(code, name, true, 0);
    }
}

public sealed record UpdatePositionCommand(string Code, CatalogUpdateRequest? Body, AdminActor Actor) : ICommand<Result<CatalogItemDto>>;

public sealed class UpdatePositionHandler(AuthDbContext db, AuditLog audit) : ICommandHandler<UpdatePositionCommand, Result<CatalogItemDto>>
{
    public async ValueTask<Result<CatalogItemDto>> Handle(UpdatePositionCommand command, CancellationToken cancellationToken)
    {
        var code = OrgCatalogRules.RouteCode(command.Code);
        string detail, name;
        bool active;
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var all = await db.Positions.ToListAsync(cancellationToken);
            if (all.FirstOrDefault(p => p.Code == code) is not { } current) return ApiError.NotFound("Không tìm thấy chức vụ.");
            var validated = OrgAdmin.ValidateUpdate(command.Body);
            if (validated.Error is { } invalid) return invalid;
            (name, active) = validated.Value;
            var key = InputText.Key(name);
            if (all.Any(p => p.Code != code && InputText.Key(p.Name) == key)) return OrgAdmin.NameTaken(name);

            detail = OrgAdmin.Changes(current.Name, current.Active, name, active);
            current.Name = name;
            current.Active = active;
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        await audit.WriteAsync(command.Actor.Ip, "position.update", command.Actor.UserName, $"Sửa chức vụ {code}: {detail}.");
        var counts = await PositionQueries.UserCountsAsync(db, cancellationToken);
        return new CatalogItemDto(code, name, active, counts.GetValueOrDefault(code));
    }
}
