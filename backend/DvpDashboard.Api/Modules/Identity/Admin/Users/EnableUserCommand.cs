using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;

namespace DvpDashboard.Api.Modules.Identity.Admin.Users;

/// <summary>Mở khoá, gỡ luôn khoá tạm do nhập sai mật khẩu.</summary>
public sealed record EnableUserCommand(string Id, AdminActor Actor) : ICommand<Result<Unit>>;

public sealed class EnableUserHandler(UserManager<AppUser> users, AuditLog audit) : ICommandHandler<EnableUserCommand, Result<Unit>>
{
    public async ValueTask<Result<Unit>> Handle(EnableUserCommand command, CancellationToken cancellationToken)
    {
        // Phiên của người đã bị khoá không tới được đây (SessionGuardMiddleware), nhưng vẫn chặn: tự mở khoá mình là tự thao tác.
        if (command.Id == command.Actor.Id)
            return ApiError.Conflict("self_action", "Không thể tự mở khoá tài khoản của mình.");
        var user = await users.FindByIdAsync(command.Id);
        if (user is null) return UserAdmin.UserNotFound();

        user.IsDisabled = false;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return AdminProblems.FromIdentity(result, UserAdmin.Subject);

        await audit.WriteAsync(command.Actor.Ip, "user.enable", command.Actor.UserName, $"Mở khoá tài khoản {user.UserName}.");
        return Unit.Value;
    }
}
