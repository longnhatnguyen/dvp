using DvpDashboard.Api.Modules.Identity.Admin.Org;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;

namespace DvpDashboard.Api.Modules.Identity.Admin;

/// <summary>
/// Danh mục phòng ban và chức vụ (contract v1.16 mục 18.3, 18.4). Không có DELETE: thôi dùng thì đặt <c>active = false</c>, người đang thuộc
/// phòng/chức vụ đó giữ nguyên. Mã không đổi sau khi tạo. Đọc được với admin:users (form tài khoản cần danh sách) hoặc admin:org; ghi cần admin:org.
/// </summary>
internal static class OrgAdmin
{
    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/departments", async (ISender sender, CancellationToken ct) => Results.Ok(await sender.Send(new ListDepartmentsQuery(), ct)))
            .RequirePermission(Permissions.AdminUsers, Permissions.AdminOrg);
        admin.MapPost("/departments", async (CatalogCreateRequest? body, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateDepartmentCommand(body, actor), ct)).ToResult(created => Results.Created((string?)null, created)))
            .RequirePermission(Permissions.AdminOrg);
        admin.MapPut("/departments/{code}", async (string code, CatalogUpdateRequest? body, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdateDepartmentCommand(code, body, actor), ct)).ToResult(value => Results.Ok(value)))
            .RequirePermission(Permissions.AdminOrg);

        admin.MapGet("/positions", async (ISender sender, CancellationToken ct) => Results.Ok(await sender.Send(new ListPositionsQuery(), ct)))
            .RequirePermission(Permissions.AdminUsers, Permissions.AdminOrg);
        admin.MapPost("/positions", async (CatalogCreateRequest? body, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreatePositionCommand(body, actor), ct)).ToResult(created => Results.Created((string?)null, created)))
            .RequirePermission(Permissions.AdminOrg);
        admin.MapPut("/positions/{code}", async (string code, CatalogUpdateRequest? body, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdatePositionCommand(code, body, actor), ct)).ToResult(value => Results.Ok(value)))
            .RequirePermission(Permissions.AdminOrg);
    }

    /// <summary>Kiểm body của POST: mã (chữ hoa) và tên đã làm sạch, hoặc lỗi 400.</summary>
    internal static Result<(string Code, string Name)> ValidateCreate(CatalogCreateRequest? body)
    {
        var errors = new Dictionary<string, string[]>();
        var code = OrgCatalogRules.Code(body?.Code, errors);
        var name = OrgCatalogRules.Name(body?.Name, errors);
        return errors.Count > 0 ? ApiError.Validation(errors) : (code!, name!);
    }

    /// <summary>Kiểm body của PUT: tên đã làm sạch và trạng thái, hoặc lỗi 400.</summary>
    internal static Result<(string Name, bool Active)> ValidateUpdate(CatalogUpdateRequest? body)
    {
        var errors = new Dictionary<string, string[]>();
        var name = OrgCatalogRules.Name(body?.Name, errors);
        if (body?.Active is null) errors["active"] = ["Chọn đang dùng hay ngừng dùng."];
        return errors.Count > 0 ? ApiError.Validation(errors) : (name!, body!.Active!.Value);
    }

    /// <summary>Trùng tên với mục khác (không phân biệt hoa thường): 400 <c>errors.name</c>, không phải 409 (contract 18.3).</summary>
    internal static ApiError NameTaken(string name) => ApiError.Validation("name", $"Đã có mục khác tên '{name}'.");

    /// <summary>Nội dung nhật ký sửa: đổi tên, ngừng dùng / dùng lại.</summary>
    internal static string Changes(string oldName, bool oldActive, string name, bool active)
    {
        var changes = new List<string>();
        if (oldName != name) changes.Add($"tên '{oldName}' → '{name}'");
        if (oldActive != active) changes.Add(active ? "dùng lại" : "ngừng dùng");
        return changes.Count == 0 ? "không đổi gì" : string.Join("; ", changes);
    }
}
