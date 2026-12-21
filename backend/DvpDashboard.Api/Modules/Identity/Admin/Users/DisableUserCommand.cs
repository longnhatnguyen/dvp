using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Users;

/// <summary>Khoá tài khoản và huỷ mọi phiên của người đó trong ≤ 1 phút. Đã khoá rồi thì thành công, không ghi nhật ký.</summary>
public sealed record DisableUserCommand(string Id, AdminActor Actor) : ICommand<Result<Unit>>;

public sealed class DisableUserHandler(UserManager<AppUser> users, AuthDbContext db, AuditLog audit)
    : ICommandHandler<DisableUserCommand, Result<Unit>>
{
    public async ValueTask<Result<Unit>> Handle(DisableUserCommand command, CancellationToken cancellationToken)
    {
        if (command.Id == command.Actor.Id)
            return ApiError.Conflict("self_action", "Không thể tự khoá tài khoản của mình.");
        var user = await users.FindByIdAsync(command.Id);
        if (user is null) return UserAdmin.UserNotFound();
        // Khoá không mang concurrencyStamp: ghi chồng với việc người đó tự đổi mật khẩu hay đăng nhập thì đọc lại và thử lại,
        // không bắt admin bấm lại.
        for (var attempt = 1; ; attempt++)
        {
            if (user.IsDisabled) return Unit.Value;
            await using var tx = await AdminWriteLock.BeginAsync(db, cancellationToken);
            if (await AdminProblems.HoldsSystemRoleAsync(db, user.Id) && !await AdminProblems.OtherActiveSystemAdminExistsAsync(db, user.Id))
                return AdminProblems.LastAdmin();
            user.IsDisabled = true;
            var result = await users.UpdateSecurityStampAsync(user);
            if (result.Succeeded)
            {
                await tx.CommitAsync();
                break;
            }
            if (attempt == 3 || !result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
                return AdminProblems.FromIdentity(result, UserAdmin.Subject);
            await tx.RollbackAsync();
            await db.Entry(user).ReloadAsync(cancellationToken);
        }

        await audit.WriteAsync(command.Actor.Ip, "user.disable", command.Actor.UserName, $"Khoá tài khoản {user.UserName}.");
        return Unit.Value;
    }
}
