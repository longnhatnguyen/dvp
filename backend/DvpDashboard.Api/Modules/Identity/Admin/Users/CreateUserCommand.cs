using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Ingestion.Sync;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Users;

/// <summary>Tạo tài khoản với mật khẩu tạm (bắt đổi ở lần đăng nhập đầu).</summary>
public sealed record CreateUserCommand(CreateUserRequest? Body, AdminActor Actor) : ICommand<Result<CreateUserResultDto>>;

public sealed class CreateUserHandler(UserManager<AppUser> users, AuthDbContext db, DepartmentCatalog data, AuditLog audit)
    : ICommandHandler<CreateUserCommand, Result<CreateUserResultDto>>
{
    public async ValueTask<Result<CreateUserResultDto>> Handle(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var body = command.Body;
        var errors = new Dictionary<string, string[]>();
        var userName = (body?.UserName ?? "").Trim().ToLowerInvariant();
        if (!UserAdmin.UserNamePattern().IsMatch(userName))
            errors["userName"] = ["Tên đăng nhập dài 3–32 ký tự, chỉ gồm chữ thường không dấu, chữ số và các ký tự . _ -"];
        else if (userName == SyncScheduler.AutoUser)
            errors["userName"] = ["Tên đăng nhập 'auto' dành cho đồng bộ tự động."];
        var profile = await UserAdmin.ValidateProfileAsync(body?.FullName, body?.DepartmentCode, body?.RoleIds,
            UserAdmin.PositionChoice.Of(body?.PositionCode), existing: null, db, data, errors);
        if (errors.Count > 0) return ApiError.Validation(errors);
        if (await users.FindByNameAsync(userName) is not null) return UserAdmin.UserNameTaken(userName);

        var user = new AppUser
        {
            UserName = userName, FullName = profile.FullName, DepartmentCode = profile.DepartmentCode, PositionCode = profile.PositionCode,
            MustChangePassword = true,
        };
        var temporaryPassword = PasswordGenerator.Generate();
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            // Đọc lại vai trò trong transaction: vai trò có thể vừa bị xoá hoặc đổi tên sau bước validate.
            if (await UserAdmin.FreshRolesAsync(db, profile.Roles) is not { } roleNames) return UserAdmin.RoleGone();
            if (await UserAdmin.PositionUnavailableAsync(db, profile.PositionCode, current: null) is { } position) return position;
            var actorIsSystem = await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id);
            if (!actorIsSystem && await AdminProblems.AnyRoleHasAdminPermissionAsync(db, roleNames))
                return AdminProblems.AdminRoleNeedsSystem();
            user.PasswordIssuedByNonSystemAdmin = !actorIsSystem;
            IdentityResult result;
            try
            {
                result = await users.CreateAsync(user, temporaryPassword);
            }
            catch (DbUpdateException)
            {
                // Hai admin tạo cùng tên cùng lúc: chỉ mục unique của tên đăng nhập chặn người đến sau.
                return UserAdmin.UserNameTaken(userName);
            }
            if (result.Succeeded)
            {
                try
                {
                    result = await users.AddToRolesAsync(user, roleNames);
                }
                catch (InvalidOperationException)
                {
                    return UserAdmin.RoleGone();
                }
            }
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, UserAdmin.Subject);
            await tx.CommitAsync();
        }

        // Nhật ký ghi sau commit, ngoài khoá quản trị (AdminWriteLock).
        await audit.WriteAsync(command.Actor.Ip, "user.create", command.Actor.UserName,
            $"Tạo tài khoản {userName}: {profile.FullName}; phòng {profile.DepartmentCode ?? "—"}; chức vụ {profile.PositionCode ?? "—"}; vai trò {UserAdmin.RoleList(profile.Roles.Select(r => r.Name))}.");
        var summary = await UserAdmin.SummaryAsync(db, user, data);
        return new CreateUserResultDto(summary, temporaryPassword);
    }
}
