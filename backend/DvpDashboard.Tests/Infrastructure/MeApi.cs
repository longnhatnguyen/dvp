using System.Net;
using System.Text.Json.Nodes;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>Tài khoản mới (đã đổi mật khẩu tạm) để test dữ liệu cá nhân (contract v1.15 mục 17) không dùng chung dữ liệu với test khác.</summary>
public static class MeApi
{
    public static async Task<(ApiSession Session, string Id)> NewUserAsync(DvpApiFactory factory, string userName)
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var (id, temporary, _) = await admin.CreateUserAsync(userName, "HCNS", "Nhân sự");
        var (session, _) = await AdminApi.ActivateAsync(factory, userName, temporary);
        await session.MeAsync();
        return (session, id);
    }

    /// <summary>Bộ lọc hợp lệ tối thiểu: tháng mới nhất, so cùng kỳ.</summary>
    public static object Filter(string name) =>
        new { name, periodType = "month", compare = "yoy", latest = true, year = (int?)null, index = (int?)null, date = (string?)null, from = (string?)null, to = (string?)null };

    public static async Task<JsonObject> CreateFilterAsync(ApiSession session, object body)
    {
        using var response = await session.PostAsync("/api/me/filters", body);
        await Expect.Status(response, HttpStatusCode.Created);
        return await Json.ReadObjectAsync(response);
    }

    public static async Task<List<string>> FilterNamesAsync(ApiSession session) =>
        Json.Objects(await session.GetArrayAsync("/api/me/filters")).Select(f => (string)f["name"]!).ToList();

    public static async Task<List<string>> FavoritesAsync(ApiSession session) =>
        Json.Strings((await session.GetObjectAsync("/api/me/favorites"))["reportIds"]);
}
