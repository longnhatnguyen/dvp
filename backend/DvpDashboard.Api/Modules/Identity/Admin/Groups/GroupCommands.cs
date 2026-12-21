using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin.Groups;

/// <summary>Danh sách nhóm theo tên, kèm vai trò và thành viên.</summary>
public sealed record ListGroupsQuery : IQuery<List<GroupDto>>;

public sealed class ListGroupsHandler(AuthDbContext db) : IQueryHandler<ListGroupsQuery, List<GroupDto>>
{
    public async ValueTask<List<GroupDto>> Handle(ListGroupsQuery query, CancellationToken cancellationToken) =>
        await GroupAdmin.LoadAsync(db, cancellationToken);
}

/// <summary>Tạo nhóm cùng vai trò và thành viên.</summary>
public sealed record CreateGroupCommand(GroupRequest? Body, AdminActor Actor) : ICommand<Result<GroupDto>>;

public sealed class CreateGroupHandler(AuthDbContext db, AuditLog audit) : ICommandHandler<CreateGroupCommand, Result<GroupDto>>
{
    public async ValueTask<Result<GroupDto>> Handle(CreateGroupCommand command, CancellationToken cancellationToken)
    {
        var validated = GroupAdmin.Validate(command.Body, requireStamp: false);
        if (validated.Error is { } invalid) return invalid;
        var input = validated.Value!;
        var group = new UserGroup { Name = input.Name, NameNormalized = input.NameKey, Description = input.Description };

        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var resolved = await GroupAdmin.ResolveIdsAsync(db, input, cancellationToken);
            if (resolved.Error is { } missing) return missing;
            input = resolved.Value!;
            if (await AdminProblems.AnyRoleIdHasAdminPermissionAsync(db, input.RoleIds)) return GroupAdmin.AdminRole();
            if (await AdminProblems.AnyUserHasAdminPermissionAsync(db, input.UserIds)
                && !await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id))
                return GroupAdmin.PrivilegedMemberNeedsSystem();
            if (await db.Groups.AnyAsync(g => g.NameNormalized == input.NameKey, cancellationToken)) return GroupAdmin.NameTaken(input.Name);

            db.Groups.Add(group);
            db.GroupRoles.AddRange(input.RoleIds.Select(id => new GroupRole { GroupId = group.Id, RoleId = id }));
            db.GroupMembers.AddRange(input.UserIds.Select(id => new GroupMember { GroupId = group.Id, UserId = id }));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException e) when (DbErrors.IsUniqueViolation(e, GroupAdmin.NameIndex))
            {
                return GroupAdmin.NameTaken(input.Name); // Chỉ mục unique của tên chặn người tạo trùng đến sau.
            }
            await tx.CommitAsync(cancellationToken);
        }

        var (roles, users) = await GroupAdmin.NamesAsync(db, input.RoleIds, input.UserIds, cancellationToken);
        await audit.WriteAsync(command.Actor.Ip, "group.create", command.Actor.UserName,
            $"Tạo nhóm '{group.Name}': vai trò {InputText.NameList(roles.Values)}; thành viên {InputText.NameList(users.Values)}.");
        return (await GroupAdmin.LoadAsync(db, cancellationToken, group.Id)).Single();
    }
}

/// <summary>Sửa tên, mô tả, vai trò, thành viên của nhóm. concurrencyStamp bắt buộc (409 khi form đã cũ).</summary>
public sealed record UpdateGroupCommand(string Id, GroupRequest? Body, AdminActor Actor) : ICommand<Result<GroupDto>>;

public sealed class UpdateGroupHandler(AuthDbContext db, AuditLog audit) : ICommandHandler<UpdateGroupCommand, Result<GroupDto>>
{
    public async ValueTask<Result<GroupDto>> Handle(UpdateGroupCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Groups.AnyAsync(g => g.Id == command.Id, cancellationToken)) return GroupAdmin.NotFound();
        var validated = GroupAdmin.Validate(command.Body, requireStamp: true);
        if (validated.Error is { } invalid) return invalid;
        var input = validated.Value!;

        string oldName;
        List<string> addedRoles, removedRoles, addedUsers, removedUsers;
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var group = await db.Groups.SingleOrDefaultAsync(g => g.Id == command.Id, cancellationToken);
            if (group is null) return GroupAdmin.NotFound();
            // Form mở trước khi người khác sửa nhóm thì không được lưu đè, kẻo thêm lại người hay vai trò người kia vừa bỏ.
            if (command.Body!.ConcurrencyStamp != group.ConcurrencyStamp) return GroupAdmin.Stale();
            var resolved = await GroupAdmin.ResolveIdsAsync(db, input, cancellationToken);
            if (resolved.Error is { } missing) return missing;
            input = resolved.Value!;
            if (await AdminProblems.AnyRoleIdHasAdminPermissionAsync(db, input.RoleIds)) return GroupAdmin.AdminRole();

            var roleRows = await db.GroupRoles.Where(r => r.GroupId == group.Id).ToListAsync(cancellationToken);
            var memberRows = await db.GroupMembers.Where(m => m.GroupId == group.Id).ToListAsync(cancellationToken);
            var currentRoles = roleRows.Select(r => r.RoleId).ToList();
            var currentUsers = memberRows.Select(m => m.UserId).ToList();
            addedRoles = input.RoleIds.Except(currentRoles, StringComparer.Ordinal).ToList();
            removedRoles = currentRoles.Except(input.RoleIds, StringComparer.Ordinal).ToList();
            addedUsers = input.UserIds.Except(currentUsers, StringComparer.Ordinal).ToList();
            removedUsers = currentUsers.Except(input.UserIds, StringComparer.Ordinal).ToList();
            // Thêm hoặc bỏ tài khoản đang giữ quyền quản trị: chỉ người giữ vai trò hệ thống (như thao tác lên tài khoản đó ở mục 6).
            if (await AdminProblems.AnyUserHasAdminPermissionAsync(db, addedUsers.Concat(removedUsers).ToList())
                && !await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id))
                return GroupAdmin.PrivilegedMemberNeedsSystem();
            if (await db.Groups.AnyAsync(g => g.Id != group.Id && g.NameNormalized == input.NameKey, cancellationToken))
                return GroupAdmin.NameTaken(input.Name);

            oldName = group.Name;
            group.Name = input.Name;
            group.NameNormalized = input.NameKey;
            group.Description = input.Description;
            group.ConcurrencyStamp = Guid.NewGuid().ToString();
            db.GroupRoles.RemoveRange(roleRows.Where(r => removedRoles.Contains(r.RoleId)));
            db.GroupRoles.AddRange(addedRoles.Select(id => new GroupRole { GroupId = group.Id, RoleId = id }));
            db.GroupMembers.RemoveRange(memberRows.Where(m => removedUsers.Contains(m.UserId)));
            db.GroupMembers.AddRange(addedUsers.Select(id => new GroupMember { GroupId = group.Id, UserId = id }));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return GroupAdmin.Stale();
            }
            catch (DbUpdateException e) when (DbErrors.IsUniqueViolation(e, GroupAdmin.NameIndex))
            {
                return GroupAdmin.NameTaken(input.Name);
            }
            await tx.CommitAsync(cancellationToken);
        }

        var (roles, users) = await GroupAdmin.NamesAsync(db, [.. addedRoles, .. removedRoles], [.. addedUsers, .. removedUsers], cancellationToken);
        var changes = new List<string>();
        if (oldName != input.Name) changes.Add($"tên '{oldName}' → '{input.Name}'");
        if (addedRoles.Count > 0) changes.Add($"thêm vai trò {InputText.NameList(addedRoles.Select(roles.GetValueOrDefault))}");
        if (removedRoles.Count > 0) changes.Add($"bỏ vai trò {InputText.NameList(removedRoles.Select(roles.GetValueOrDefault))}");
        if (addedUsers.Count > 0) changes.Add($"thêm thành viên {InputText.NameList(addedUsers.Select(users.GetValueOrDefault))}");
        if (removedUsers.Count > 0) changes.Add($"bỏ thành viên {InputText.NameList(removedUsers.Select(users.GetValueOrDefault))}");
        await audit.WriteAsync(command.Actor.Ip, "group.update", command.Actor.UserName,
            $"Sửa nhóm '{input.Name}': {(changes.Count == 0 ? "chỉ sửa mô tả hoặc không đổi gì" : string.Join("; ", changes))}.");
        return (await GroupAdmin.LoadAsync(db, cancellationToken, command.Id)).Single();
    }
}

/// <summary>Xoá nhóm: thành viên mất quyền từ nhóm (≤ 1 phút). Nhóm có tài khoản giữ quyền quản trị thì cần vai trò hệ thống.</summary>
public sealed record DeleteGroupCommand(string Id, AdminActor Actor) : ICommand<Result<Unit>>;

public sealed class DeleteGroupHandler(AuthDbContext db, AuditLog audit) : ICommandHandler<DeleteGroupCommand, Result<Unit>>
{
    public async ValueTask<Result<Unit>> Handle(DeleteGroupCommand command, CancellationToken cancellationToken)
    {
        string name;
        int memberCount;
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var group = await db.Groups.SingleOrDefaultAsync(g => g.Id == command.Id, cancellationToken);
            if (group is null) return GroupAdmin.NotFound();
            var members = await db.GroupMembers.Where(m => m.GroupId == group.Id).Select(m => m.UserId).ToListAsync(cancellationToken);
            // Xoá nhóm là bỏ mọi thành viên khỏi nhóm: cùng luật với bỏ từng người (contract 18.5).
            if (await AdminProblems.AnyUserHasAdminPermissionAsync(db, members)
                && !await AdminProblems.HoldsSystemRoleAsync(db, command.Actor.Id))
                return GroupAdmin.PrivilegedMemberNeedsSystem();
            name = group.Name;
            memberCount = members.Count;
            db.Groups.Remove(group); // Thành viên và vai trò của nhóm xoá theo (cascade).
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        await audit.WriteAsync(command.Actor.Ip, "group.delete", command.Actor.UserName, $"Xoá nhóm '{name}' ({memberCount} thành viên).");
        return Unit.Value;
    }
}
