using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Roles;

/// <summary>Xoá vai trò không còn tài khoản nào giữ và không còn gắn với nhóm nào (v1.16). Không xoá được vai trò hệ thống.</summary>
public sealed record DeleteRoleCommand(string Id, AdminActor Actor) : ICommand<Result<Unit>>;

public sealed class DeleteRoleHandler(RoleManager<AppRole> roles, AuthDbContext db, AuditLog audit)
    : ICommandHandler<DeleteRoleCommand, Result<Unit>>
{
    public async ValueTask<Result<Unit>> Handle(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        var role = await roles.FindByIdAsync(command.Id);
        if (role is null) return RoleAdmin.RoleNotFound();
        if (role.IsSystem) return ApiError.Conflict("system_role", "Không xoá được vai trò hệ thống.");
        if (await AdminProblems.RoleHasAdminPermissionAsync(db, role.Id) && !await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id))
            return AdminProblems.AdminRoleNeedsSystem();

        // Khoá quản trị (AdminWriteLock) để không ai kịp gán vai trò này cho tài khoản giữa lúc kiểm tra và lúc xoá.
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var userCount = await db.UserRoles.CountAsync(ur => ur.RoleId == role.Id);
            if (userCount > 0)
                return ApiError.Conflict("role_in_use", $"Vai trò đang được gán cho {userCount} tài khoản. Gỡ vai trò khỏi các tài khoản đó trước.");
            var groupCount = await db.GroupRoles.CountAsync(gr => gr.RoleId == role.Id);
            if (groupCount > 0)
                return ApiError.Conflict("role_in_use", $"Vai trò đang gắn với {groupCount} nhóm. Gỡ vai trò khỏi các nhóm đó trước.");
            var result = await roles.DeleteAsync(role);
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, RoleAdmin.Subject);
            await tx.CommitAsync();
        }

        await audit.WriteAsync(command.Actor.Ip, "role.delete", command.Actor.UserName, $"Xoá vai trò '{role.Name}'.");
        return Unit.Value;
    }
}
