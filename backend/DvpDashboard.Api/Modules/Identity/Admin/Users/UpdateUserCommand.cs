using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Users;

/// <summary>
/// Sửa họ tên, phòng, vai trò. Không huỷ phiên: quyền mới có hiệu lực trong ≤ 1 phút (security stamp giữ nguyên).
/// concurrencyStamp bắt buộc: form mở trước khi người khác sửa thì không được lưu đè (409).
/// </summary>
public sealed record UpdateUserCommand(string Id, UpdateUserRequest? Body, AdminActor Actor) : ICommand<Result<UserSummaryDto>>;

public sealed class UpdateUserHandler(UserManager<AppUser> users, AuthDbContext db, DepartmentCatalog data, AuditLog audit)
    : ICommandHandler<UpdateUserCommand, Result<UserSummaryDto>>
{
    public async ValueTask<Result<UserSummaryDto>> Handle(UpdateUserCommand command, CancellationToken cancellationToken)
    {
        var body = command.Body;
        var user = await users.FindByIdAsync(command.Id);
        if (user is null) return UserAdmin.UserNotFound();
        var errors = new Dictionary<string, string[]>();
        var profile = await UserAdmin.ValidateProfileAsync(body?.FullName, body?.DepartmentCode, body?.RoleIds,
            body is null ? new UserAdmin.PositionChoice(Keep: true, null) : UserAdmin.PositionChoice.Of(body.PositionCode), user, db, data, errors);
        if (string.IsNullOrWhiteSpace(body?.ConcurrencyStamp)) errors["concurrencyStamp"] = ["Thiếu concurrencyStamp. Tải lại tài khoản rồi thử lại."];
        if (errors.Count > 0) return ApiError.Validation(errors);
        if (body!.ConcurrencyStamp != user.ConcurrencyStamp) return UserAdmin.Stale();

        var before = (user.FullName, user.DepartmentCode, user.PositionCode);
        IList<string> currentRoles;
        List<string> newRoles;
        // Khoá quản trị (AdminWriteLock) để 2 thao tác đồng thời không cùng vượt qua kiểm tra admin cuối cùng.
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            // Đọc lại vai trò trong transaction: vai trò có thể vừa bị xoá hoặc đổi tên sau bước validate.
            if (await UserAdmin.FreshRolesAsync(db, profile.Roles) is not { } fresh) return UserAdmin.RoleGone();
            if (await UserAdmin.PositionUnavailableAsync(db, profile.PositionCode, before.PositionCode) is { } position) return position;
            newRoles = fresh;
            var addsSystemRole = await db.Roles.AsNoTracking().AnyAsync(r => newRoles.Contains(r.Name!) && r.IsSystem);
            currentRoles = await users.GetRolesAsync(user);
            if (!user.IsDisabled && !addsSystemRole
                && await AdminProblems.HoldsSystemRoleAsync(db, user.Id)
                && !await AdminProblems.OtherActiveSystemAdminExistsAsync(db, user.Id))
                return AdminProblems.LastAdmin();
            var toRemove = currentRoles.Except(newRoles, StringComparer.Ordinal).ToList();
            var toAdd = newRoles.Except(currentRoles, StringComparer.Ordinal).ToList();
            // Gán hoặc gỡ vai trò có quyền admin:* chỉ dành cho người giữ vai trò hệ thống, kể cả với chính mình:
            // người chỉ có admin:users không được tự nâng mình lên quản lý vai trò hay xem nhật ký.
            if (await AdminProblems.AnyRoleHasAdminPermissionAsync(db, toRemove.Concat(toAdd))
                && !await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id))
                return AdminProblems.AdminRoleNeedsSystem();
            // Người không giữ vai trò hệ thống đã cấp mật khẩu cho tài khoản này và biết nó, kể cả khi sau đó mật khẩu đã được đổi
            // (người đổi có thể chính là người cấp): cấp quyền quản trị lúc này thì người đó đăng nhập thay được (I1, I1-bis).
            // Đọc lại trong transaction; lần ghi dưới còn so ConcurrencyStamp nên reset chen ngang cũng bị 409.
            if (toAdd.Count > 0
                && await db.Users.AsNoTracking().AnyAsync(u => u.Id == user.Id && u.PasswordIssuedByNonSystemAdmin)
                && await AdminProblems.AnyRoleHasAdminPermissionAsync(db, toAdd))
                return AdminProblems.TemporaryPassword(
                    "Mật khẩu của tài khoản này do người không giữ vai trò hệ thống cấp. Quản trị hệ thống cần đặt lại mật khẩu tài khoản trước khi cấp quyền quản trị.");

            user.FullName = profile.FullName;
            user.DepartmentCode = profile.DepartmentCode;
            user.PositionCode = profile.PositionCode;
            // Mỗi lần lưu Identity sinh ConcurrencyStamp mới và so với bản đã đọc: 2 lần lưu chồng nhau thì người sau nhận 409.
            var result = await users.UpdateAsync(user);
            try
            {
                if (result.Succeeded && toRemove.Count > 0) result = await users.RemoveFromRolesAsync(user, toRemove);
                if (result.Succeeded && toAdd.Count > 0) result = await users.AddToRolesAsync(user, toAdd);
            }
            catch (InvalidOperationException)
            {
                return UserAdmin.RoleGone(); // Identity ném khi vai trò không còn tồn tại.
            }
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, UserAdmin.Subject);
            await tx.CommitAsync();
        }

        var changes = new List<string>();
        if (before.FullName != user.FullName) changes.Add($"họ tên {before.FullName} → {user.FullName}");
        if (before.DepartmentCode != user.DepartmentCode) changes.Add($"phòng {before.DepartmentCode ?? "—"} → {user.DepartmentCode ?? "—"}");
        if (before.PositionCode != user.PositionCode) changes.Add($"chức vụ {before.PositionCode ?? "—"} → {user.PositionCode ?? "—"}");
        if (!currentRoles.Order(StringComparer.Ordinal).SequenceEqual(newRoles.Order(StringComparer.Ordinal)))
            changes.Add($"vai trò {UserAdmin.RoleList(currentRoles)} → {UserAdmin.RoleList(newRoles)}");
        await audit.WriteAsync(command.Actor.Ip, "user.update", command.Actor.UserName,
            $"Sửa tài khoản {user.UserName}: {(changes.Count == 0 ? "không đổi gì" : string.Join("; ", changes))}.");
        return await UserAdmin.SummaryAsync(db, user, data);
    }
}
