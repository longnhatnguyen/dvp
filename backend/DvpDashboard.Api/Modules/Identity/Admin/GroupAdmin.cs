using DvpDashboard.Api.Modules.Identity.Admin.Groups;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin;

/// <summary>
/// Nhóm người dùng (contract v1.16 mục 18.5). Đổi nhóm, thành viên, vai trò của nhóm không huỷ phiên: quyền mới có hiệu lực trong ≤ 1 phút
/// vì claims đọc lại từ DB (<see cref="EffectiveAccess"/>) mỗi lần kiểm security stamp.
/// Chống leo thang: nhóm không mang vai trò có admin:* (409 group_admin_role); thêm/bỏ tài khoản đang giữ admin:* cần vai trò hệ thống (403).
/// Mọi lệnh ghi đi qua <see cref="AdminWriteLock"/>: kiểm "vai trò có admin:*", "tài khoản giữ admin:*" tuần tự với sửa vai trò và gán vai trò.
/// </summary>
internal static class GroupAdmin
{
    internal const string Subject = "Nhóm";

    /// <summary>Chỉ mục unique của tên nhóm (AuthDbContext, migration AdminExtrasV116).</summary>
    internal const string NameIndex = "IX_Groups_NameNormalized";

    internal sealed record GroupInput(string Name, string NameKey, string Description, List<string> RoleIds, List<string> UserIds);

    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/groups", async (ISender sender, CancellationToken ct) => Results.Ok(await sender.Send(new ListGroupsQuery(), ct)))
            .RequirePermission(Permissions.AdminGroups, Permissions.AdminUsers);
        admin.MapPost("/groups", async (GroupRequest? body, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateGroupCommand(body, actor), ct)).ToResult(created => Results.Created((string?)null, created)))
            .RequirePermission(Permissions.AdminGroups);
        admin.MapPut("/groups/{id}", async (string id, GroupRequest? body, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdateGroupCommand(id, body, actor), ct)).ToResult(value => Results.Ok(value)))
            .RequirePermission(Permissions.AdminGroups);
        admin.MapDelete("/groups/{id}", async (string id, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteGroupCommand(id, actor), ct)).ToResult(_ => Results.NoContent()))
            .RequirePermission(Permissions.AdminGroups);
    }

    /// <summary>Kiểm dạng (400). Id trùng thì gộp; tồn tại hay không kiểm ở handler, trong khoá quản trị.</summary>
    internal static Result<GroupInput> Validate(GroupRequest? body, bool requireStamp)
    {
        var errors = new Dictionary<string, string[]>();
        if (requireStamp && string.IsNullOrWhiteSpace(body?.ConcurrencyStamp))
            errors["concurrencyStamp"] = ["Thiếu concurrencyStamp. Tải lại nhóm rồi thử lại."];
        var name = InputText.Clean(body?.Name);
        if (name is not { Length: >= 2 and <= GroupRules.NameMaxLength }) errors["name"] = [$"Tên nhóm dài 2–{GroupRules.NameMaxLength} ký tự."];
        var description = InputText.Clean(body?.Description);
        if (description is null || description.Length > GroupRules.DescriptionMaxLength)
            errors["description"] = [$"Mô tả tối đa {GroupRules.DescriptionMaxLength} ký tự."];

        var roleIds = Ids(body?.RoleIds);
        if (roleIds is null) errors["roleIds"] = ["Có vai trò không tồn tại."];
        var userIds = Ids(body?.UserIds);
        if (userIds is null) errors["userIds"] = ["Có tài khoản không tồn tại."];
        else if (userIds.Count > GroupRules.MaxMembers) errors["userIds"] = [$"Nhóm có tối đa {GroupRules.MaxMembers} thành viên."];

        if (errors.Count > 0) return ApiError.Validation(errors);
        return new GroupInput(name!, InputText.Key(name!), description!, roleIds!, userIds!);
    }

    /// <summary>Null (không gửi) là rỗng; phần tử null hoặc trống là id không tồn tại (trả null).</summary>
    private static List<string>? Ids(IReadOnlyList<string?>? raw) =>
        raw is null ? [] : raw.Any(string.IsNullOrWhiteSpace) ? null : raw.Select(id => id!).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Kiểm id tồn tại (đọc trong khoá quản trị; thiếu → 400 đúng trường) và thay id gửi lên bằng id lưu trong DB. SQL Server so khoá chuỗi
    /// không phân biệt hoa thường nên "ABC…" vẫn tìm thấy "abc…"; lưu nguyên id gửi lên thì mọi phép so Ordinal về sau (thêm/bớt, nhật ký,
    /// nhóm của tài khoản, groupCount) lệch với DB. Giữ thứ tự gửi lên, gộp trùng sau chuẩn hoá. Mọi bước sau chỉ dùng id đã chuẩn hoá.
    /// </summary>
    internal static async Task<Result<GroupInput>> ResolveIdsAsync(AuthDbContext db, GroupInput input, CancellationToken ct)
    {
        var roleIds = input.RoleIds.Count == 0 ? [] : await db.Roles.Where(r => input.RoleIds.Contains(r.Id)).Select(r => r.Id).ToListAsync(ct);
        var userIds = input.UserIds.Count == 0 ? [] : await db.Users.Where(u => input.UserIds.Contains(u.Id)).Select(u => u.Id).ToListAsync(ct);
        var roles = Canonical(input.RoleIds, roleIds);
        var users = Canonical(input.UserIds, userIds);
        var errors = new Dictionary<string, string[]>();
        if (roles is null) errors["roleIds"] = ["Có vai trò không tồn tại hoặc vừa bị xoá."];
        if (users is null) errors["userIds"] = ["Có tài khoản không tồn tại."];
        if (errors.Count > 0) return ApiError.Validation(errors);
        return input with { RoleIds = roles!, UserIds = users! };
    }

    /// <summary>
    /// Id trong DB ứng với từng id gửi lên (không phân biệt hoa thường, như SQL Server tìm); null nếu có id không tìm thấy. Khoá chính không
    /// thể có 2 id chỉ khác hoa thường (collation CI), nên mỗi id gửi lên ứng với tối đa 1 id trong DB.
    /// </summary>
    private static List<string>? Canonical(List<string> requested, List<string> stored)
    {
        var byKey = stored.ToDictionary(id => id, StringComparer.OrdinalIgnoreCase);
        var result = new List<string>(requested.Count);
        foreach (var id in requested)
        {
            if (!byKey.TryGetValue(id, out var canonical)) return null;
            if (!result.Contains(canonical, StringComparer.Ordinal)) result.Add(canonical);
        }
        return result;
    }

    internal static ApiError AdminRole() => ApiError.Conflict("group_admin_role",
        "Nhóm không được gắn vai trò có quyền quản trị. Quyền quản trị chỉ gán thẳng cho tài khoản.");

    internal static ApiError NameTaken(string name) => ApiError.Conflict("group_name_taken", $"Đã có nhóm tên '{name}'.");

    internal static ApiError NotFound() => ApiError.NotFound("Không tìm thấy nhóm.");

    internal static ApiError Stale() => ApiError.Conflict("concurrency_conflict", "Nhóm vừa được người khác sửa. Tải lại rồi thử lại.");

    internal static ApiError PrivilegedMemberNeedsSystem() => ApiError.Forbidden(
        "Có tài khoản giữ quyền quản trị trong danh sách thêm/bỏ. Chỉ tài khoản giữ vai trò hệ thống mới được thêm hoặc bỏ tài khoản đó khỏi nhóm.");

    /// <summary>Nhóm kèm vai trò và thành viên, theo tên (Ordinal, như danh sách vai trò). <paramref name="groupId"/>: chỉ 1 nhóm.</summary>
    internal static async Task<List<GroupDto>> LoadAsync(AuthDbContext db, CancellationToken ct, string? groupId = null)
    {
        var groups = db.Groups.AsNoTracking();
        var roleRows = from gr in db.GroupRoles join r in db.Roles on gr.RoleId equals r.Id select new { gr.GroupId, r.Id, r.Name };
        var memberRows = from m in db.GroupMembers
                         join u in db.Users on m.UserId equals u.Id
                         select new { m.GroupId, u.Id, u.UserName, u.FullName, u.IsDisabled, u.LockoutEnd };
        if (groupId is not null)
        {
            groups = groups.Where(g => g.Id == groupId);
            roleRows = roleRows.Where(x => x.GroupId == groupId);
            memberRows = memberRows.Where(x => x.GroupId == groupId);
        }
        var list = await groups.ToListAsync(ct);
        var roles = (await roleRows.ToListAsync(ct)).ToLookup(x => x.GroupId);
        var members = (await memberRows.ToListAsync(ct)).ToLookup(x => x.GroupId);
        return list
            .OrderBy(g => g.Name, StringComparer.Ordinal)
            .Select(g => new GroupDto(g.Id, g.Name, g.Description,
                roles[g.Id].Select(r => new RoleRefDto(r.Id, r.Name ?? "")).OrderBy(r => r.Name, StringComparer.Ordinal).ToList(),
                members[g.Id].Select(m => new GroupMemberDto(m.Id, m.UserName ?? "", m.FullName, UserAdmin.StatusOf(m.IsDisabled, m.LockoutEnd)))
                    .OrderBy(m => m.UserName, StringComparer.Ordinal).ToList(),
                g.ConcurrencyStamp))
            .ToList();
    }

    /// <summary>Tên vai trò, tên đăng nhập theo id (cho nhật ký).</summary>
    internal static async Task<(Dictionary<string, string> Roles, Dictionary<string, string> Users)> NamesAsync(
        AuthDbContext db, IEnumerable<string> roleIds, IEnumerable<string> userIds, CancellationToken ct)
    {
        var r = roleIds.Distinct().ToList();
        var u = userIds.Distinct().ToList();
        var roles = r.Count == 0 ? [] : await db.Roles.Where(x => r.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name ?? "", ct);
        var users = u.Count == 0 ? [] : await db.Users.Where(x => u.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.UserName ?? "", ct);
        return (roles, users);
    }
}
