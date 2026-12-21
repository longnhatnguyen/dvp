using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Roles;

/// <summary>Sửa tên, mô tả, quyền của vai trò. concurrencyStamp bắt buộc (409 khi form đã cũ).</summary>
public sealed record UpdateRoleCommand(string Id, RoleRequest? Body, AdminActor Actor) : ICommand<Result<RoleDto>>;

public sealed class UpdateRoleHandler(RoleManager<AppRole> roles, AuthDbContext db, AuditLog audit)
    : ICommandHandler<UpdateRoleCommand, Result<RoleDto>>
{
    public async ValueTask<Result<RoleDto>> Handle(UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        var body = command.Body;
        var role = await roles.FindByIdAsync(command.Id);
        if (role is null) return RoleAdmin.RoleNotFound();
        if (RoleAdmin.Validate(body) is not { } input || string.IsNullOrWhiteSpace(body!.ConcurrencyStamp))
            return ApiError.Validation(RoleAdmin.Errors(body, requireStamp: true));
        // Form mở trước khi người khác sửa vai trò này thì không được lưu đè, kẻo cấp lại quyền người kia vừa gỡ.
        if (body.ConcurrencyStamp != role.ConcurrencyStamp) return RoleAdmin.Stale();
        if (await roles.FindByNameAsync(input.Name) is { } other && other.Id != role.Id) return RoleAdmin.NameTaken(input.Name);
        // Vai trò hệ thống phải giữ quyền quản lý tài khoản và vai trò, nếu không có thể không còn ai sửa được quyền.
        if (role.IsSystem && !(input.Permissions.Contains(Permissions.AdminUsers) && input.Permissions.Contains(Permissions.AdminRoles)))
            return ApiError.Conflict("system_role", "Không bỏ được quyền quản lý tài khoản hoặc quản lý vai trò khỏi vai trò hệ thống.");

        var oldName = role.Name;
        List<string> oldPermissions;
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var claims = await db.RoleClaims.Where(c => c.RoleId == role.Id && c.ClaimType == AppClaims.Permission).ToListAsync();
            oldPermissions = claims.Select(c => c.ClaimValue ?? "").ToList();
            // Vai trò có quyền admin:* trước hoặc sau khi sửa: chỉ người giữ vai trò hệ thống được sửa.
            if ((oldPermissions.Any(RoleAdmin.IsAdminPermission) || input.Permissions.Any(RoleAdmin.IsAdminPermission))
                && !await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id))
                return AdminProblems.AdminRoleNeedsSystem();
            // Quyền quản trị không bao giờ đi qua nhóm (contract v1.16 mục 18.5): vai trò đang gắn với nhóm thì không nhận quyền admin:*.
            // Khác 403 ở trên: đây là trạng thái của vai trò, người giữ vai trò hệ thống cũng bị chặn cho tới khi gỡ vai trò khỏi các nhóm.
            if (input.Permissions.Any(RoleAdmin.IsAdminPermission) && await db.GroupRoles.AnyAsync(gr => gr.RoleId == role.Id, cancellationToken))
                return ApiError.Conflict("role_in_group",
                    "Vai trò đang gắn với nhóm người dùng nên không nhận quyền quản trị. Gỡ vai trò khỏi các nhóm trước.");
            // Vai trò nhận thêm quyền admin:* thì mọi tài khoản đang giữ nó cũng nhận: không cho khi có tài khoản mà mật khẩu do người
            // không giữ vai trò hệ thống cấp (người đó đăng nhập thay được, I1-bis). Tính cả tài khoản bị khoá, vì mở khoá không đi qua bước kiểm này.
            if (input.Permissions.Any(p => RoleAdmin.IsAdminPermission(p) && !oldPermissions.Contains(p)))
            {
                var pending = await (from ur in db.UserRoles
                                     join u in db.Users on ur.UserId equals u.Id
                                     where ur.RoleId == role.Id && u.PasswordIssuedByNonSystemAdmin
                                     select u.Id).CountAsync();
                if (pending > 0)
                    return AdminProblems.TemporaryPassword(
                        $"Có {pending} tài khoản giữ vai trò này có mật khẩu do người không giữ vai trò hệ thống cấp. Quản trị hệ thống cần đặt lại mật khẩu các tài khoản đó trước khi thêm quyền quản trị cho vai trò.");
            }

            role.Name = input.Name;
            role.Description = input.Description;
            var result = await roles.UpdateAsync(role);
            if (!result.Succeeded) return AdminProblems.FromIdentity(result, RoleAdmin.Subject);

            db.RoleClaims.RemoveRange(claims.Where(c => !input.Permissions.Contains(c.ClaimValue ?? "")));
            db.RoleClaims.AddRange(input.Permissions.Where(p => !oldPermissions.Contains(p)).Select(p => RoleAdmin.NewClaim(role.Id, p)));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        var changes = new List<string>();
        if (oldName != role.Name) changes.Add($"tên '{oldName}' → '{role.Name}'");
        if (!oldPermissions.Order(StringComparer.Ordinal).SequenceEqual(input.Permissions.Order(StringComparer.Ordinal)))
            changes.Add($"quyền {RoleAdmin.PermissionList(oldPermissions)} → {RoleAdmin.PermissionList(input.Permissions)}");
        await audit.WriteAsync(command.Actor.Ip, "role.update", command.Actor.UserName,
            $"Sửa vai trò '{role.Name}': {(changes.Count == 0 ? "chỉ sửa mô tả hoặc không đổi gì" : string.Join("; ", changes))}.");
        var userCount = await db.UserRoles.CountAsync(ur => ur.RoleId == role.Id);
        var groupCount = await db.GroupRoles.CountAsync(gr => gr.RoleId == role.Id);
        return RoleAdmin.ToDto(role, input.Permissions, userCount, groupCount);
    }
}
