using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc v1.15 mục 17.5 #1–#4, #6: bộ lọc đã lưu, quyền riêng tư, XSRF, validate, giới hạn, xoá theo tài khoản.</summary>
public sealed class SavedFilterTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    [Fact]
    public async Task User_cannot_read_update_or_delete_filters_of_another_user()
    {
        var (a, _) = await MeApi.NewUserAsync(factory, "bl.a1");
        var (b, _) = await MeApi.NewUserAsync(factory, "bl.b1");
        using var sessionA = a;
        using var sessionB = b;
        var created = await MeApi.CreateFilterAsync(b, MeApi.Filter("Của B"));
        var id = (int)created["id"]!;

        Assert.Empty(await sessionA.GetArrayAsync("/api/me/filters"));
        using (var put = await a.PutAsync($"/api/me/filters/{id}", MeApi.Filter("A chiếm")))
            await Expect.Problem(put, HttpStatusCode.NotFound, "not_found");
        using (var delete = await a.DeleteAsync($"/api/me/filters/{id}"))
            await Expect.Problem(delete, HttpStatusCode.NotFound, "not_found");
        // Cùng 404 với id không có: không đoán được id nào đang có người dùng.
        using (var missing = await a.DeleteAsync("/api/me/filters/999999"))
            await Expect.Problem(missing, HttpStatusCode.NotFound, "not_found");
        // A trùng tên với B không sao: tên chỉ duy nhất trong 1 tài khoản.
        await MeApi.CreateFilterAsync(a, MeApi.Filter("Của B"));

        var mine = await b.GetArrayAsync("/api/me/filters");
        var only = Assert.Single(mine)!.AsObject();
        Assert.Equal(id, (int)only["id"]!);
        Assert.Equal("Của B", (string?)only["name"]);
        Assert.Equal(["Của B"], await MeApi.FilterNamesAsync(a));
    }

    [Fact]
    public async Task Writes_need_xsrf_reads_need_login_and_password_change_blocks()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "bl.xsrf");
        using var _ = session;
        var id = (int)(await MeApi.CreateFilterAsync(session, MeApi.Filter("Có sẵn")))["id"]!;

        using (var post = await session.SendAsync(HttpMethod.Post, "/api/me/filters", MeApi.Filter("Không XSRF"), withXsrf: false))
            await Expect.Problem(post, HttpStatusCode.BadRequest, "xsrf_invalid");
        using (var put = await session.SendAsync(HttpMethod.Put, $"/api/me/filters/{id}", MeApi.Filter("Không XSRF"), withXsrf: false))
            await Expect.Problem(put, HttpStatusCode.BadRequest, "xsrf_invalid");
        using (var delete = await session.SendAsync(HttpMethod.Delete, $"/api/me/filters/{id}", withXsrf: false))
            await Expect.Problem(delete, HttpStatusCode.BadRequest, "xsrf_invalid");
        using (var favorites = await session.SendAsync(HttpMethod.Put, "/api/me/favorites", new { reportIds = new[] { "tp_monthly" } }, withXsrf: false))
            await Expect.Problem(favorites, HttpStatusCode.BadRequest, "xsrf_invalid");
        Assert.Equal(["Có sẵn"], await MeApi.FilterNamesAsync(session));
        Assert.Empty(await MeApi.FavoritesAsync(session));

        using var anonymous = new ApiSession(factory);
        foreach (var url in new[] { "/api/me/filters", "/api/me/favorites" })
        {
            using var response = await anonymous.GetAsync(url);
            await Expect.Problem(response, HttpStatusCode.Unauthorized, "unauthenticated");
        }

        var admin = await AdminApi.LoginAsync(factory);
        using var __ = admin.Session;
        var (_, temporary, _) = await admin.CreateUserAsync("bl.doimk", "HCNS", "Nhân sự");
        using var pending = new ApiSession(factory);
        await pending.LoginAsync("bl.doimk", temporary);
        foreach (var url in new[] { "/api/me/filters", "/api/me/favorites" })
        {
            using var response = await pending.GetAsync(url);
            await Expect.Problem(response, HttpStatusCode.Forbidden, "must_change_password");
        }
        using (var post = await pending.PostAsync("/api/me/filters", MeApi.Filter("Chưa đổi mật khẩu")))
            await Expect.Problem(post, HttpStatusCode.Forbidden, "must_change_password");
        using (var put = await pending.PutAsync("/api/me/favorites", new { reportIds = new[] { "tp_monthly" } }))
            await Expect.Problem(put, HttpStatusCode.Forbidden, "must_change_password");
    }

    /// <summary>(body JSON, trường lỗi mong đợi). Kỳ dùng năm xa ngoài dữ liệu: server không kiểm theo dataStart/dataEnd.</summary>
    private static readonly (string Json, string Field)[] InvalidBodies =
    [
        ("""{"name":"","periodType":"month","compare":"yoy","latest":true}""", "name"),
        ("""{"name":"   ","periodType":"month","compare":"yoy","latest":true}""", "name"),
        ($$"""{"name":"{{new string('x', 61)}}","periodType":"month","compare":"yoy","latest":true}""", "name"),
        ("""{"periodType":"month","compare":"yoy","latest":true}""", "name"),
        ("""{"name":"t","periodType":"custom","compare":"yoy","latest":true}""", "latest"),
        ("""{"name":"t","periodType":"month","compare":"yoy","latest":true,"year":2026}""", "latest"),
        ("""{"name":"t","periodType":"day","compare":"yoy","latest":true,"date":"2026-12-01"}""", "latest"),
        ("""{"name":"t","periodType":"month","compare":"yoy"}""", "latest"),
        ("""{"name":"t","periodType":"month","compare":"yoy","latest":false,"year":2026}""", "index"),
        ("""{"name":"t","periodType":"month","compare":"yoy","latest":false,"index":5}""", "year"),
        ("""{"name":"t","periodType":"year","compare":"yoy","latest":false}""", "year"),
        ("""{"name":"t","periodType":"day","compare":"yoy","latest":false}""", "date"),
        ("""{"name":"t","periodType":"mtd","compare":"yoy","latest":false,"date":"18/12/2026"}""", "date"),
        ("""{"name":"t","periodType":"qtd","compare":"yoy","latest":false,"date":"2026-02-30"}""", "date"),
        ("""{"name":"t","periodType":"custom","compare":"yoy","latest":false,"to":"2026-12-01"}""", "from"),
        ("""{"name":"t","periodType":"custom","compare":"yoy","latest":false,"from":"2026-12-01"}""", "to"),
        ("""{"name":"t","periodType":"ytd","compare":"prev","latest":true}""", "compare"),
        ("""{"name":"t","periodType":"ytd","compare":"prev","latest":false,"date":"2026-12-01"}""", "compare"),
        ("""{"name":"t","periodType":"month","latest":true}""", "compare"),
        ("""{"name":"t","periodType":"month","compare":"plan","latest":true}""", "compare"),
        ("""{"name":"t","periodType":"month","compare":"yoy","latest":false,"year":2026,"index":13}""", "index"),
        ("""{"name":"t","periodType":"quarter","compare":"yoy","latest":false,"year":2026,"index":5}""", "index"),
        ("""{"name":"t","periodType":"week","compare":"yoy","latest":false,"year":2026,"index":54}""", "index"),
        ("""{"name":"t","periodType":"week","compare":"yoy","latest":false,"year":2026,"index":0}""", "index"),
        ("""{"name":"t","periodType":"custom","compare":"yoy","latest":false,"from":"2026-12-10","to":"2026-12-01"}""", "to"),
        ("""{"name":"t","periodType":"custom","compare":"yoy","latest":false,"from":"2026-01-01","to":"2027-01-02"}""", "to"),
        ("""{"name":"t","periodType":"realtime","compare":"yoy","latest":true}""", "periodType"),
        ("""{"name":"t","periodType":"shift","compare":"yoy","latest":true}""", "periodType"),
        ("""{"name":"t","periodType":"Month","compare":"yoy","latest":true}""", "periodType"),
        ("""{"name":"t","compare":"yoy","latest":true}""", "periodType"),
    ];

    [Fact]
    public async Task Invalid_filters_return_validation_error_on_the_contract_field()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "bl.validate");
        using var _ = session;
        await MeApi.CreateFilterAsync(session, MeApi.Filter("Tháng này"));
        var id = (int)(await MeApi.CreateFilterAsync(session, MeApi.Filter("Khác")))["id"]!;

        foreach (var (json, field) in InvalidBodies)
        {
            using var post = await session.PostAsync("/api/me/filters", JsonNode.Parse(json));
            await ExpectField(post, field, json);
            using var put = await session.PutAsync($"/api/me/filters/{id}", JsonNode.Parse(json)!);
            await ExpectField(put, field, json);
        }

        // Trùng tên: không phân biệt hoa thường, sau trim, kể cả dạng Unicode tổ hợp (NFD) của cùng chữ.
        foreach (var duplicate in new[] { "Tháng này", "  THÁNG NÀY ", "tháng này" })
        {
            using var post = await session.PostAsync("/api/me/filters", MeApi.Filter(duplicate));
            await Expect.Problem(post, HttpStatusCode.Conflict, "filter_name_taken");
            using var put = await session.PutAsync($"/api/me/filters/{id}", MeApi.Filter(duplicate));
            await Expect.Problem(put, HttpStatusCode.Conflict, "filter_name_taken");
        }
        // Đổi hoa thường tên của chính nó thì được.
        using (var rename = await session.PutAsync($"/api/me/filters/{id}", MeApi.Filter("KHÁC")))
            await Expect.Status(rename, HttpStatusCode.OK);

        Assert.Equal(["KHÁC", "Tháng này"], await MeApi.FilterNamesAsync(session));
    }

    private static async Task ExpectField(HttpResponseMessage response, string field, string json)
    {
        var problem = await Expect.Problem(response, HttpStatusCode.BadRequest, "validation");
        var errors = problem["errors"]?.AsObject();
        Assert.True(errors is not null && errors.ContainsKey(field),
            $"{response.RequestMessage?.Method} {json}: mong đợi errors.{field}, nhận {problem["errors"]?.ToJsonString()}");
    }

    [Fact]
    public async Task Valid_filters_store_only_parameters_of_their_type_and_list_in_vietnamese_order()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "bl.valid");
        using var _ = session;

        var custom = await MeApi.CreateFilterAsync(session, new
        {
            name = "  Dầu  ", periodType = "custom", compare = "prev", latest = false, year = 2020, index = 3, date = "2026-01-01",
            from = "2024-01-01", to = "2024-12-31", // 366 ngày: đúng giới hạn
        });
        Assert.Equal("Dầu", (string?)custom["name"]);
        Assert.Equal("custom", (string?)custom["periodType"]);
        Assert.Equal("prev", (string?)custom["compare"]);
        Assert.False((bool)custom["latest"]!);
        Assert.Null(custom["year"]);
        Assert.Null(custom["index"]);
        Assert.Null(custom["date"]);
        Assert.Equal("2024-01-01", (string?)custom["from"]);
        Assert.Equal("2024-12-31", (string?)custom["to"]);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$", (string?)custom["createdAt"]);

        var week = await MeApi.CreateFilterAsync(session, new
            { name = "đá", periodType = "week", compare = "yoy", latest = false, year = 1990, index = 53, date = "2026-01-01" });
        Assert.Equal(1990, (int?)week["year"]);
        Assert.Equal(53, (int?)week["index"]);
        Assert.Null(week["date"]);

        var day = await MeApi.CreateFilterAsync(session, new
            { name = "Bộ lọc", periodType = "ytd", compare = "yoy", latest = false, date = "2030-02-28", year = 2026 });
        Assert.Equal("2030-02-28", (string?)day["date"]);
        Assert.Null(day["year"]);

        var latest = await MeApi.CreateFilterAsync(session, new { name = "Ăn", periodType = "qtd", compare = "prev", latest = true });
        Assert.True((bool)latest["latest"]!);
        await MeApi.CreateFilterAsync(session, new { name = "an toàn", periodType = "year", compare = "yoy", latest = true, date = "", from = " " });

        // vi-VN, không phân biệt hoa thường: a < ă < b < d < đ (Ordinal sẽ xếp chữ hoa và chữ có dấu khác hẳn).
        Assert.Equal(["an toàn", "Ăn", "Bộ lọc", "Dầu", "đá"], await MeApi.FilterNamesAsync(session));

        var id = (int)custom["id"]!;
        using var put = await session.PutAsync($"/api/me/filters/{id}", new { name = "Dầu", periodType = "month", compare = "yoy", latest = false, year = 2026, index = 12 });
        await Expect.Status(put, HttpStatusCode.OK);
        var updated = await Json.ReadObjectAsync(put);
        Assert.Equal(id, (int)updated["id"]!);
        Assert.Equal((string?)custom["createdAt"], (string?)updated["createdAt"]);
        Assert.Equal(12, (int?)updated["index"]);
        Assert.Null(updated["from"]);
        Assert.Null(updated["to"]);
    }

    [Fact]
    public async Task Twenty_first_filter_is_rejected_until_one_is_deleted()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "bl.limit");
        using var _ = session;
        var ids = new List<int>();
        for (var i = 1; i <= 20; i++)
            ids.Add((int)(await MeApi.CreateFilterAsync(session, MeApi.Filter($"Bộ lọc {i}")))["id"]!);

        using (var over = await session.PostAsync("/api/me/filters", MeApi.Filter("Bộ lọc 21")))
            await Expect.Problem(over, HttpStatusCode.Conflict, "filter_limit");

        using (var delete = await session.DeleteAsync($"/api/me/filters/{ids[0]}"))
            await Expect.Status(delete, HttpStatusCode.NoContent);
        using (var again = await session.DeleteAsync($"/api/me/filters/{ids[0]}"))
            await Expect.Problem(again, HttpStatusCode.NotFound, "not_found");
        await MeApi.CreateFilterAsync(session, MeApi.Filter("Bộ lọc 21"));

        var names = await MeApi.FilterNamesAsync(session);
        Assert.Equal(20, names.Count);
        Assert.DoesNotContain("Bộ lọc 1", names);
        Assert.Contains("Bộ lọc 21", names);
    }

    [Fact]
    public async Task Concurrent_update_and_delete_of_same_filter_never_fail_with_server_error()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "bl.putdel");
        using var _ = session;
        // Không tất định: mỗi vòng PUT và DELETE cùng id chạy song song; PUT đọc thấy dòng rồi DELETE xoá trước lúc PUT ghi thì trước đây ra 500.
        for (var round = 0; round < 15; round++)
        {
            var id = (int)(await MeApi.CreateFilterAsync(session, MeApi.Filter($"Vòng {round}")))["id"]!;
            var put = session.PutAsync($"/api/me/filters/{id}", MeApi.Filter($"Vòng {round} sửa"));
            var delete = session.DeleteAsync($"/api/me/filters/{id}");
            using var putResponse = await put;
            using var deleteResponse = await delete;
            Assert.True(putResponse.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound,
                $"Vòng {round}: PUT nhận {(int)putResponse.StatusCode} {await putResponse.Content.ReadAsStringAsync()}");
            if (putResponse.StatusCode == HttpStatusCode.NotFound) await Expect.Problem(putResponse, HttpStatusCode.NotFound, "not_found");
            await Expect.Status(deleteResponse, HttpStatusCode.NoContent);
        }
        Assert.Empty(await MeApi.FilterNamesAsync(session));
    }

    [Fact]
    public async Task Concurrent_creates_never_exceed_the_limit_or_duplicate_a_name()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "bl.race");
        using var _ = session;
        for (var i = 1; i <= 19; i++) await MeApi.CreateFilterAsync(session, MeApi.Filter($"Có {i}"));

        // Nhiều tab cùng lưu: 8 lần khác tên tranh 1 chỗ còn lại. Không tất định: bỏ khoá theo tài khoản thì test chỉ đỏ ở một phần số lần chạy
        // (thử 18/12: 1/4), nên xanh không chứng minh có khoá; đỏ thì chắc chắn có lỗi.
        var responses = await Task.WhenAll(
            Enumerable.Range(1, 8).Select(i => session.PostAsync("/api/me/filters", MeApi.Filter($"Mới {i}"))));
        try
        {
            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
            Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        }
        finally
        {
            foreach (var r in responses) r.Dispose();
        }
        Assert.Equal(20, (await MeApi.FilterNamesAsync(session)).Count);
    }

    [Fact]
    public async Task Deleting_the_account_deletes_its_filters_and_favorites()
    {
        var (gone, goneId) = await MeApi.NewUserAsync(factory, "bl.xoa");
        var (kept, keptId) = await MeApi.NewUserAsync(factory, "bl.giu");
        using var _ = gone;
        using var __ = kept;
        foreach (var session in new[] { gone, kept })
        {
            await MeApi.CreateFilterAsync(session, MeApi.Filter("Tháng này"));
            using var put = await session.PutAsync("/api/me/favorites", new { reportIds = new[] { "tp_monthly", "ov_teu" } });
            await Expect.Status(put, HttpStatusCode.OK);
        }

        // App không có API xoá tài khoản (chỉ khoá); xoá thẳng như khi dọn DB.
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var result = await users.DeleteAsync((await users.FindByIdAsync(goneId))!);
            Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AuthDbContext>();
        Assert.Equal(0, await db.SavedFilters.CountAsync(f => f.UserId == goneId));
        Assert.Equal(0, await db.FavoriteReports.CountAsync(f => f.UserId == goneId));
        Assert.Equal(1, await db.SavedFilters.CountAsync(f => f.UserId == keptId));
        Assert.Equal(2, await db.FavoriteReports.CountAsync(f => f.UserId == keptId));
    }
}
