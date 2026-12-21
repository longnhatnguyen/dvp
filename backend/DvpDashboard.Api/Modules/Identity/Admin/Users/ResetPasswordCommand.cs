using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Users;

/// <summary>Cấp mật khẩu tạm, bắt đổi ở lần đăng nhập sau, gỡ khoá tạm, huỷ mọi phiên cũ trong ≤ 1 phút.</summary>
public sealed record ResetPasswordCommand(string Id, AdminActor Actor) : ICommand<Result<TemporaryPasswordDto>>;

public sealed class ResetPasswordHandler(UserManager<AppUser> users, AuthDbContext db, AuditLog audit)
    : ICommandHandler<ResetPasswordCommand, Result<TemporaryPasswordDto>>
{
    public async ValueTask<Result<TemporaryPasswordDto>> Handle(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var actorId = command.Actor.Id;
        if (command.Id == actorId)
            return ApiError.Conflict("self_action", "Không tự đặt lại mật khẩu của mình. Dùng chức năng Đổi mật khẩu.");

        var temporaryPassword = PasswordGenerator.Generate();
        AppUser? user;
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            user = await users.FindByIdAsync(command.Id);
            if (user is null) return UserAdmin.UserNotFound();
            // Kiểm lại GuardPrivilegedTarget trong transaction: filter chạy trước, tài khoản có thể vừa được cấp admin:* ở giữa,
            // khi đó người chỉ có admin:users lại cầm mật khẩu tạm của tài khoản quản trị.
            var actorIsSystem = await AdminProblems.HoldsSystemRoleAsync(db, actorId);
            if (!actorIsSystem && await AdminProblems.UserHasAdminPermissionAsync(db, user.Id))
                return AdminProblems.PrivilegedTargetNeedsSystem();

            user.PasswordHash = users.PasswordHasher.HashPassword(user, temporaryPassword);
            user.MustChangePassword = true;
            // Người cấp biết mật khẩu tạm: ghi lại để chặn cấp quyền quản trị nếu người cấp không giữ vai trò hệ thống (I1-bis).
            user.PasswordIssuedByNonSystemAdmin = !actorIsSystem;
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
            // Đổi security stamp và lưu mọi thay đổi trên trong 1 lần ghi.
            var result = await users.UpdateSecurityStampAsync(user);
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, UserAdmin.Subject);
            await tx.CommitAsync();
        }

        await audit.WriteAsync(command.Actor.Ip, "user.reset_password", command.Actor.UserName, $"Đặt lại mật khẩu cho {user.UserName}.");
        return new TemporaryPasswordDto(temporaryPassword);
    }
}
