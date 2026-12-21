using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Roles;

/// <summary>Tạo vai trò cùng danh sách quyền.</summary>
public sealed record CreateRoleCommand(RoleRequest? Body, AdminActor Actor) : ICommand<Result<RoleDto>>;

public sealed class CreateRoleHandler(RoleManager<AppRole> roles, AuthDbContext db, AuditLog audit)
    : ICommandHandler<CreateRoleCommand, Result<RoleDto>>
{
    public async ValueTask<Result<RoleDto>> Handle(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        if (RoleAdmin.Validate(command.Body) is not { } input) return RoleAdmin.ValidationOf(command.Body);
        // Vai trò mang quyền admin:* chỉ người giữ vai trò hệ thống được tạo, sửa, xoá.
        if (input.Permissions.Any(RoleAdmin.IsAdminPermission) && !await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id))
            return AdminProblems.AdminRoleNeedsSystem();
        if (await roles.FindByNameAsync(input.Name) is not null) return RoleAdmin.NameTaken(input.Name);

        var role = new AppRole { Name = input.Name, Description = input.Description };
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            IdentityResult result;
            try
            {
                result = await roles.CreateAsync(role);
            }
            catch (DbUpdateException)
            {
                return RoleAdmin.NameTaken(input.Name); // Tạo trùng tên cùng lúc: chỉ mục unique chặn người đến sau.
            }
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, RoleAdmin.Subject);
            db.RoleClaims.AddRange(input.Permissions.Select(p => RoleAdmin.NewClaim(role.Id, p)));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        await audit.WriteAsync(command.Actor.Ip, "role.create", command.Actor.UserName,
            $"Tạo vai trò '{role.Name}', quyền {RoleAdmin.PermissionList(input.Permissions)}.");
        return RoleAdmin.ToDto(role, input.Permissions, 0, 0);
    }
}
