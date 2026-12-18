using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>
/// Test bắt buộc v1.16 #3 (contract mục 18.3, 18.4): phòng ban và chức vụ sửa được, không xoá; tài khoản chỉ nhận phòng/chức vụ đang dùng,
/// giữ được giá trị đã ngừng dùng; PUT tài khoản không gửi positionCode thì giữ chức vụ. Mỗi test có DB riêng (danh mục là toàn cục).
/// </summary>
public sealed class OrgCatalogTests
{
    private static async Task<JsonObject> ItemAsync(ApiSession session, string catalog, string code) =>
        Json.Objects(await session.GetArrayAsync($"/api/admin/{catalog}")).SingleOrDefault(d => (string?)d["code"] == code)
        ?? throw new Xunit.Sdk.XunitException($"Không có {catalog} '{code}'.");

    private static async Task<JsonObject> CreateOkAsync(ApiSession session, string catalog, string code, string name)
    {
        using var response = await session.PostAsync($"/api/admin/{catalog}", new { code, name });
        await Expect.Status(response, HttpStatusCode.Created);
        return await Json.ReadObjectAsync(response);
    }

    private static async Task<JsonObject> UpdateOkAsync(ApiSession session, string catalog, string code, string name, bool active)
    {
        using var response = await session.PutAsync($"/api/admin/{catalog}/{code}", new { name, active });
        await Expect.Status(response, HttpStatusCode.OK);
        return await Json.ReadObjectAsync(response);
    }

    private static Task<HttpResponseMessage> CreateUserAsync(AdminApi admin, string userName, string? departmentCode, string? positionCode,
        string roleId) =>
        admin.Session.PostAsync("/api/admin/users",
            new { userName, fullName = $"Người thử {userName}", departmentCode, positionCode, roleIds = new[] { roleId } });

    /// <summary>PUT tài khoản với body tuỳ ý (để thử có/không có trường positionCode), giữ nguyên phần còn lại.</summary>
    private static async Task<HttpResponseMessage> PutUserAsync(AdminApi admin, string userName, Func<JsonObject, object> body)
    {
        var user = await admin.UserAsync(userName);
        return await admin.Session.PutAsync($"/api/admin/users/{user["id"]}", body(user));
    }

    private static string[] RoleIds(JsonObject user) => Json.Objects(user["roles"]).Select(r => (string)r["id"]!).ToArray();

    [Theory]
    [InlineData("departments", "department")]
    [InlineData("positions", "position")]
    public async Task Create_rename_deactivate_and_validate(string catalog, string kind)
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var seeded = Json.Objects(await admin.Session.GetArrayAsync($"/api/admin/{catalog}")).ToList();
        var takenName = (string)seeded[0]["name"]!;

        // Tạo: mã chuyển chữ hoa, đang dùng, chưa ai thuộc; xếp sau các mục seed.
        var created = await CreateOkAsync(admin.Session, catalog, " it-2 ", "  Công nghệ\u0007 thông tin ");
        Assert.Equal("IT-2", (string?)created["code"]);
        Assert.Equal("Công nghệ thông tin", (string?)created["name"]);
        Assert.True((bool)created["active"]!);
        Assert.Equal(0, (int)created["userCount"]!);
        Assert.Equal("IT-2", (string?)Json.Objects(await admin.Session.GetArrayAsync($"/api/admin/{catalog}")).Last()["code"]);

        // Mã trùng khác hoa thường → 409; tên trùng (khác hoa thường) → 400 errors.name; mã sai dạng → 400 errors.code.
        using (var dup = await admin.Session.PostAsync($"/api/admin/{catalog}", new { code = "It-2", name = "Tên khác" }))
            await Expect.Problem(dup, HttpStatusCode.Conflict, $"{kind}_code_taken");
        using (var dupName = await admin.Session.PostAsync($"/api/admin/{catalog}", new { code = "MOI", name = takenName.ToUpperInvariant() }))
            await Expect.ValidationError(dupName, "name");
        foreach (var bad in new[] { "A", "AB CD", "ĐT", "ABCDEFGHIJKLMNOPQ", "" })
        {
            using var response = await admin.Session.PostAsync($"/api/admin/{catalog}", new { code = bad, name = "Tên hợp lệ" });
            await Expect.ValidationError(response, "code");
        }
        using (var longName = await admin.Session.PostAsync($"/api/admin/{catalog}", new { code = "DAI", name = new string('a', 101) }))
            await Expect.ValidationError(longName, "name");

        // Đổi tên (route nhận mã không phân biệt hoa thường), rồi ngừng dùng: vẫn có trong danh sách.
        var renamed = await UpdateOkAsync(admin.Session, catalog, "it-2", "CNTT", true);
        Assert.Equal("CNTT", (string?)renamed["name"]);
        var inactive = await UpdateOkAsync(admin.Session, catalog, "IT-2", "CNTT", false);
        Assert.False((bool)inactive["active"]!);
        Assert.False((bool)(await ItemAsync(admin.Session, catalog, "IT-2"))["active"]!);

        using (var missing = await admin.Session.PutAsync($"/api/admin/{catalog}/KHONGCO", new { name = "X", active = true }))
            await Expect.Problem(missing, HttpStatusCode.NotFound, "not_found");
        using (var noActive = await admin.Session.PutAsync($"/api/admin/{catalog}/IT-2", new { name = "CNTT" }))
            await Expect.ValidationError(noActive, "active");
        using (var renameTaken = await admin.Session.PutAsync($"/api/admin/{catalog}/IT-2", new { name = takenName, active = false }))
            await Expect.ValidationError(renameTaken, "name");
        // Không có DELETE.
        using (var delete = await admin.Session.DeleteAsync($"/api/admin/{catalog}/IT-2"))
            Assert.Equal(HttpStatusCode.MethodNotAllowed, delete.StatusCode);

        var audit = Json.Objects((await admin.Session.GetObjectAsync($"/api/admin/audit?action={kind}.create,{kind}.update&pageSize=100"))["items"])
            .Select(i => (string)i["action"]!).ToList();
        Assert.Equal(1, audit.Count(a => a == $"{kind}.create"));
        Assert.Equal(2, audit.Count(a => a == $"{kind}.update"));
    }

    [Fact]
    public async Task Accounts_only_get_active_department_but_keep_an_inactive_one()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var roleId = await admin.RoleIdAsync("Khai thác");
        await CreateOkAsync(admin.Session, "departments", "CNTT", "Công nghệ thông tin");
        await admin.CreateUserAsync("nv.cntt", "CNTT", "Khai thác");
        Assert.Equal(1, (int)(await ItemAsync(admin.Session, "departments", "CNTT"))["userCount"]!);

        await UpdateOkAsync(admin.Session, "departments", "CNTT", "Công nghệ thông tin", false);

        // Tài khoản mới: không nhận phòng ngừng dùng (cũng như phòng không tồn tại).
        using (var create = await CreateUserAsync(admin, "nv.moi", "CNTT", null, roleId))
            await Expect.ValidationError(create, "departmentCode");
        using (var unknown = await CreateUserAsync(admin, "nv.moi", "KHONGCO", null, roleId))
            await Expect.ValidationError(unknown, "departmentCode");

        // Sửa tài khoản đang ở phòng ngừng dùng, giữ nguyên phòng: được.
        using (var keep = await PutUserAsync(admin, "nv.cntt", u => new
               {
                   fullName = "Đổi tên vẫn giữ phòng", departmentCode = "CNTT", roleIds = RoleIds(u), concurrencyStamp = (string?)u["concurrencyStamp"],
               }))
            await Expect.Status(keep, HttpStatusCode.OK);
        Assert.Equal("CNTT", (string?)(await admin.UserAsync("nv.cntt"))["department"]?["code"]);

        // Đổi tài khoản khác sang phòng ngừng dùng: 400, giữ phòng cũ.
        using (var move = await admin.UpdateUserAsync(Demo.TaiChinh, departmentCode: "CNTT"))
            await Expect.ValidationError(move, "departmentCode");
        Assert.Equal("TCKT", (string?)(await admin.UserAsync(Demo.TaiChinh))["department"]?["code"]);

        // Danh sách phòng gồm cả phòng ngừng dùng và số tài khoản (kể cả bị khoá).
        var departments = Json.Objects(await admin.Session.GetArrayAsync("/api/admin/departments")).ToList();
        Assert.Equal(9, departments.Count);
        Assert.Contains(departments, d => (string?)d["code"] == "CNTT" && (bool?)d["active"] == false && (int?)d["userCount"] == 1);
        Assert.True((int)departments.Single(d => (string?)d["code"] == "TCKT")["userCount"]! >= 1); // có tp.taichinh

        // Lọc danh sách tài khoản theo phòng (mã khớp đúng).
        Assert.Equal(["nv.cntt"], Json.Objects(await admin.Session.GetArrayAsync("/api/admin/users?department=CNTT")).Select(u => (string)u["userName"]!));
        Assert.Empty(await admin.Session.GetArrayAsync("/api/admin/users?department=cntt"));
    }

    [Fact]
    public async Task Positions_on_accounts_keep_when_not_sent_and_only_active_ones_can_be_assigned()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var roleId = await admin.RoleIdAsync("Khai thác");

        // Seed 5 chức vụ theo thứ tự.
        Assert.Equal(["GD", "PGD", "TP", "PP", "NV"], Json.Objects(await admin.Session.GetArrayAsync("/api/admin/positions")).Select(p => (string)p["code"]!));

        using (var create = await CreateUserAsync(admin, "nv.cv", "KTCT", "nv", roleId))
        {
            await Expect.Status(create, HttpStatusCode.Created);
            var user = (await Json.ReadObjectAsync(create))["user"]!;
            Assert.Equal("NV", (string?)user["position"]?["code"]);
            Assert.Equal("Nhân viên", (string?)user["position"]?["name"]);
        }
        Assert.Null((await admin.UserAsync(Demo.Bgd))["position"]);

        // PUT không gửi positionCode (form cũ): giữ chức vụ.
        using (var keep = await admin.UpdateUserAsync("nv.cv", roleNames: ["Khai thác"]))
            await Expect.Status(keep, HttpStatusCode.OK);
        Assert.Equal("NV", (string?)(await admin.UserAsync("nv.cv"))["position"]?["code"]);

        // Ngừng dùng NV: tài khoản mới không nhận; tài khoản đang giữ NV sửa (gửi lại NV hoặc không gửi) vẫn được; đổi sang NV thì không.
        await UpdateOkAsync(admin.Session, "positions", "NV", "Nhân viên", false);
        using (var newUser = await CreateUserAsync(admin, "nv.cv2", "KTCT", "NV", roleId))
            await Expect.ValidationError(newUser, "positionCode");
        using (var unknown = await CreateUserAsync(admin, "nv.cv2", "KTCT", "KHONGCO", roleId))
            await Expect.ValidationError(unknown, "positionCode");
        using (var resend = await PutUserAsync(admin, "nv.cv", u => new
               {
                   fullName = "Người thử nv.cv", departmentCode = "KTCT", positionCode = "NV", roleIds = RoleIds(u),
                   concurrencyStamp = (string?)u["concurrencyStamp"],
               }))
            await Expect.Status(resend, HttpStatusCode.OK);
        using (var move = await PutUserAsync(admin, Demo.Bgd, u => new
               {
                   fullName = (string?)u["fullName"], departmentCode = (string?)u["department"]?["code"], positionCode = "NV",
                   roleIds = RoleIds(u), concurrencyStamp = (string?)u["concurrencyStamp"],
               }))
            await Expect.ValidationError(move, "positionCode");

        // Đổi sang chức vụ đang dùng, rồi gửi null để bỏ chức vụ.
        using (var toTp = await PutUserAsync(admin, "nv.cv", u => new
               {
                   fullName = "Người thử nv.cv", departmentCode = "KTCT", positionCode = "TP", roleIds = RoleIds(u),
                   concurrencyStamp = (string?)u["concurrencyStamp"],
               }))
            await Expect.Status(toTp, HttpStatusCode.OK);
        Assert.Equal(["nv.cv"], Json.Objects(await admin.Session.GetArrayAsync("/api/admin/users?position=TP")).Select(u => (string)u["userName"]!));
        Assert.Equal(1, (int)(await ItemAsync(admin.Session, "positions", "TP"))["userCount"]!);
        Assert.Equal(0, (int)(await ItemAsync(admin.Session, "positions", "NV"))["userCount"]!);

        // Đổi tên chức vụ: tài khoản thấy tên mới, kể cả ở /me.
        await UpdateOkAsync(admin.Session, "positions", "TP", "Trưởng phòng ban", true);
        Assert.Equal("Trưởng phòng ban", (string?)(await admin.UserAsync("nv.cv"))["position"]?["name"]);

        using (var clear = await PutUserAsync(admin, "nv.cv", u => new
               {
                   fullName = "Người thử nv.cv", departmentCode = "KTCT", positionCode = (string?)null, roleIds = RoleIds(u),
                   concurrencyStamp = (string?)u["concurrencyStamp"],
               }))
            await Expect.Status(clear, HttpStatusCode.OK);
        Assert.Null((await admin.UserAsync("nv.cv"))["position"]);
    }

    [Fact]
    public async Task Me_shows_position()
    {
        await using var factory = new DvpApiFactory();
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        using (var create = await CreateUserAsync(admin, "nv.me", "KTCT", "PP", await admin.RoleIdAsync("Khai thác")))
        {
            await Expect.Status(create, HttpStatusCode.Created);
            var temporary = (string)(await Json.ReadObjectAsync(create))["temporaryPassword"]!;
            using var session = (await AdminApi.ActivateAsync(factory, "nv.me", temporary)).Session;
            var me = await session.MeAsync();
            Assert.Equal("PP", (string?)me["position"]?["code"]);
            Assert.Equal("Phó phòng", (string?)me["position"]?["name"]);
            Assert.Empty(Json.Strings(me["groups"]));
        }
        Assert.Null((await admin.Session.MeAsync())["position"]);
    }
}
