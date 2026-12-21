using DvpDashboard.Api.Modules.Identity.Admin.Audit;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using Mediator;
using Microsoft.AspNetCore.Identity;

namespace DvpDashboard.Api.Modules.Identity.Me;

/// <summary>
/// Dữ liệu cá nhân của tài khoản đang đăng nhập (contract v1.15 mục 17): bộ lọc đã lưu, báo cáo yêu thích.
/// Chỉ cần đăng nhập (fallback policy); bắt đổi mật khẩu và XSRF đã do middleware chặn như mọi API. Không ghi nhật ký.
/// Id tài khoản luôn lấy từ phiên, không bao giờ từ client: không có đường đọc/ghi dữ liệu của người khác.
/// </summary>
public static class MeEndpoints
{
    public static RouteGroupBuilder MapMeEndpoints(this RouteGroupBuilder api)
    {
        var me = api.MapGroup("/me");

        me.MapGet("/filters", async (HttpContext http, UserManager<AppUser> users, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new ListSavedFiltersQuery(UserId(http, users)), ct)));
        me.MapPost("/filters", async (SavedFilterRequest? body, HttpContext http, UserManager<AppUser> users, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CreateSavedFilterCommand(UserId(http, users), body), ct))
                .ToResult(created => Results.Created($"/api/me/filters/{created.Id}", created)));
        me.MapPut("/filters/{id:int}", async (int id, SavedFilterRequest? body, HttpContext http, UserManager<AppUser> users, ISender sender,
                CancellationToken ct) =>
            (await sender.Send(new UpdateSavedFilterCommand(UserId(http, users), id, body), ct)).ToResult(filter => Results.Ok(filter)));
        me.MapDelete("/filters/{id:int}", async (int id, HttpContext http, UserManager<AppUser> users, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteSavedFilterCommand(UserId(http, users), id), ct)).ToResult(_ => Results.NoContent()));

        me.MapGet("/favorites", async (HttpContext http, UserManager<AppUser> users, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetFavoritesQuery(UserId(http, users)), ct)));
        me.MapPut("/favorites", async (FavoritesRequest? body, HttpContext http, UserManager<AppUser> users, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ReplaceFavoritesCommand(UserId(http, users), body), ct)).ToResult(favorites => Results.Ok(favorites)));

        // Lịch sử đăng nhập của chính mình (contract v1.16 mục 18.2): tên lấy từ phiên, không nhận tham số user.
        me.MapGet("/login-history", async (string? page, string? pageSize, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyLoginHistoryQuery(AuditLog.Actor(http), page, pageSize), ct)).ToResult(value => Results.Ok(value)));
        return me;
    }

    /// <summary>Fallback policy bắt đăng nhập nên luôn có id; chuỗi rỗng (không thể xảy ra) chỉ khớp được không dòng nào.</summary>
    private static string UserId(HttpContext http, UserManager<AppUser> users) => users.GetUserId(http.User) ?? "";
}
