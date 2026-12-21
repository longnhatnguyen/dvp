using System.Net;
using DvpDashboard.Api.Modules.Gate;
using DvpDashboard.Api.Modules.Gate.Data;
using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>Contract v1.21 mục 22: module Quản lý vào ra ghi lượt người bằng CCCD.</summary>
public sealed class GateModuleTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private const string Id1 = "001090012345";

    private static object Body(string idNumber = Id1, string? fullName = "Nguyễn Văn A", string? dateOfBirth = "1990-05-01",
        string? gender = "Nam", string? direction = "in", string? note = "Giao hàng") =>
        new { idNumber, fullName, dateOfBirth, gender, direction, note };

    [Fact]
    public async Task Permission_tree_has_gate_module_with_history_stats_and_scan()
    {
        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var tree = await admin.Session.GetObjectAsync("/api/admin/permissions");

        var gate = Json.Objects(tree["modules"]).Single(m => (string?)m["code"] == "gate");
        Assert.Equal("active", (string?)gate["status"]);
        var screen = Assert.Single(Json.Objects(gate["screens"]));
        Assert.Equal(["gate.gt_history", "gate.gt_stats"], Json.Objects(screen["reports"]).Select(r => (string)r["code"]!));
        Assert.Equal(["gate.scan"], Json.Objects(gate["scope"]).Select(s => (string)s["code"]!));
        Assert.Equal(GateModule.HistoryView, "gate.gt_history.view");
        Assert.Equal(GateModule.StatsView, "gate.gt_stats.view");
    }

    [Fact]
    public async Task Gate_only_user_with_history_and_stats_has_no_overview()
    {
        // Tổng quan chỉ gồm chỉ tiêu Container/RoRo; quyền xem lịch sử/thống kê cổng không mở nó.
        using var session = await Rbac.UserWithAsync(factory, "baove.du", null, Rbac.GateScan, GateModule.HistoryView, GateModule.StatsView);
        var me = await session.MeAsync();
        Assert.Equal(["gate"], Json.Strings(me["tabs"]));
        Assert.Equal(["gate"], Json.Strings(me["modules"]));
    }

    [Fact]
    public async Task Scan_only_user_sees_gate_without_overview_and_cannot_read_history_or_stats()
    {
        using var session = await Rbac.UserWithAsync(factory, "chi.scan", null, Rbac.GateScan);
        var me = await session.MeAsync();
        Assert.Equal(["gate"], Json.Strings(me["tabs"]));
        Assert.Equal(["gate"], Json.Strings(me["modules"]));

        using (var created = await session.PostAsync("/api/gate/passes", Body()))
        {
            await Expect.Status(created, HttpStatusCode.Created);
            var dto = await Json.ReadObjectAsync(created);
            Assert.Equal(Id1, (string?)dto["idNumber"]);
            Assert.Equal("chi.scan", (string?)dto["recordedBy"]);
            Assert.Equal("1990-05-01", (string?)dto["dateOfBirth"]);
            Assert.EndsWith("Z", (string?)dto["at"]);
            Assert.True(DateTimeOffset.UtcNow - DateTimeOffset.Parse((string)dto["at"]!) < TimeSpan.FromMinutes(1));
        }
        var last = await session.GetObjectAsync($"/api/gate/passes/last?idNumber={Id1}");
        Assert.Equal("in", (string?)last["direction"]);
        Assert.Equal("Nguyễn Văn A", (string?)last["fullName"]);
        Assert.Null(last["note"]);
        Assert.Null(last["recordedBy"]);
        Assert.Null(last["idNumber"]);
        using (var none = await session.GetAsync("/api/gate/passes/last?idNumber=999999999999"))
            Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);

        foreach (var url in new[] { "/api/gate/passes", "/api/gate/stats" })
        {
            using var forbidden = await session.GetAsync(url);
            await Expect.Problem(forbidden, HttpStatusCode.Forbidden, "forbidden");
        }
        // /api/dashboard/gate vẫn là màn lạ (mục 21.3).
        using var dashboard = await session.GetAsync($"/api/dashboard/gate?{Demo.Nov2026}");
        await Expect.Problem(dashboard, HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task History_user_has_no_overview_and_cannot_scan()
    {
        using var session = await Rbac.UserWithAsync(factory, "chi.lichsu", null, "gate.gt_history.view");
        var me = await session.MeAsync();
        Assert.Equal(["gate"], Json.Strings(me["tabs"]));

        using (var post = await session.PostAsync("/api/gate/passes", Body()))
            await Expect.Problem(post, HttpStatusCode.Forbidden, "forbidden");
        using (var last = await session.GetAsync($"/api/gate/passes/last?idNumber={Id1}"))
            await Expect.Problem(last, HttpStatusCode.Forbidden, "forbidden");
        using (var stats = await session.GetAsync("/api/gate/stats"))
            await Expect.Problem(stats, HttpStatusCode.Forbidden, "forbidden");
        var page = await session.GetObjectAsync("/api/gate/passes");
        Assert.NotNull(page["items"]);
    }

    [Fact]
    public async Task Anonymous_gets_401()
    {
        using var session = new ApiSession(factory);
        foreach (var url in new[] { "/api/gate/passes", "/api/gate/stats", $"/api/gate/passes/last?idNumber={Id1}" })
        {
            using var response = await session.GetAsync(url);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    public static TheoryData<string, object> InvalidBodies => new()
    {
        { "idNumber", Body(idNumber: "12345678901") },
        { "idNumber", Body(idNumber: "00109001234a") },
        { "fullName", Body(fullName: "  ") },
        { "fullName", Body(fullName: new string('a', 101)) },
        { "dateOfBirth", Body(dateOfBirth: "2999-01-01") },
        { "dateOfBirth", Body(dateOfBirth: "01/05/1990") },
        { "gender", Body(gender: "Khác") },
        { "direction", Body(direction: "vao") },
        { "direction", Body(direction: null) },
        { "note", Body(note: new string('x', 501)) },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Post_validates_each_field(string field, object body)
    {
        using var session = await Rbac.UserWithAsync(factory, $"scan.{Guid.NewGuid():N}"[..20], null, Rbac.GateScan);
        using var response = await session.PostAsync("/api/gate/passes", body);
        await Expect.ValidationError(response, field);
    }

    [Fact]
    public async Task History_by_person_writes_view_gate_person_once()
    {
        using var session = await Rbac.UserWithAsync(factory, "tra.cccd", null, "gate.gt_history.view", Rbac.GateScan);
        const string id = "079200000001";
        using (var post = await session.PostAsync("/api/gate/passes", Body(idNumber: id, direction: "in")))
            await Expect.Status(post, HttpStatusCode.Created);
        using (var post = await session.PostAsync("/api/gate/passes", Body(idNumber: id, direction: "out", note: null)))
            await Expect.Status(post, HttpStatusCode.Created);

        var page = await session.GetObjectAsync($"/api/gate/passes?idNumber={id}");
        Assert.Equal(2, (int?)page["total"]);
        Assert.Equal(["out", "in"], Json.Objects(page["items"]).Select(i => (string)i["direction"]!));
        await session.GetObjectAsync($"/api/gate/passes?idNumber={id}");
        await session.GetObjectAsync("/api/gate/passes"); // không có idNumber: không ghi

        using (var bad = await session.GetAsync("/api/gate/passes?idNumber=12"))
            await Expect.ValidationError(bad, "idNumber");
        using (var wide = await session.GetAsync("/api/gate/passes?from=2025-01-01&to=2026-12-31"))
            await Expect.ValidationError(wide, "to");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var audit = await admin.Session.GetObjectAsync("/api/admin/audit?action=view.gate_person&user=tra.cccd");
        var item = Assert.Single(Json.Objects(audit["items"]));
        Assert.Contains(id, (string?)item["detail"]);
    }

    [Fact]
    public async Task Edit_pass_keeps_at_and_recorder_requires_reason_and_both_permissions()
    {
        using var session = await Rbac.UserWithAsync(factory, "sua.luot", null, "gate.gt_history.view", Rbac.GateScan);
        const string id = "079200000777";
        long passId; string at;
        using (var post = await session.PostAsync("/api/gate/passes", Body(idNumber: id, direction: "in")))
        {
            await Expect.Status(post, HttpStatusCode.Created);
            var dto = await Json.ReadObjectAsync(post);
            passId = (long)dto["id"]!; at = (string)dto["at"]!;
            Assert.Null(dto["editReason"]);
            Assert.Null(dto["editedAt"]);
        }
        var edit = new { idNumber = id, fullName = "Nguyễn Văn B", dateOfBirth = "1990-05-01", gender = "Nam", direction = "out", note = "Giao hàng", editReason = "Chọn nhầm Vào" };
        using (var put = await session.PutAsync($"/api/gate/passes/{passId}", edit))
        {
            await Expect.Status(put, HttpStatusCode.OK);
            var dto = await Json.ReadObjectAsync(put);
            Assert.Equal("out", (string?)dto["direction"]);
            Assert.Equal("Nguyễn Văn B", (string?)dto["fullName"]);
            Assert.Equal(at, (string?)dto["at"]);
            Assert.Equal("sua.luot", (string?)dto["recordedBy"]);
            Assert.Equal("Chọn nhầm Vào", (string?)dto["editReason"]);
            Assert.Equal("sua.luot", (string?)dto["editedBy"]);
            Assert.EndsWith("Z", (string?)dto["editedAt"]);
        }
        var page = await session.GetObjectAsync($"/api/gate/passes?idNumber={id}");
        Assert.Equal("Chọn nhầm Vào", (string?)Json.Objects(page["items"]).Single()["editReason"]);

        // Trường tuỳ chọn không gửi hoặc rỗng: xoá về null, không giữ cũ.
        using (var clear = await session.PutAsync($"/api/gate/passes/{passId}", new { idNumber = id, fullName = "Nguyễn Văn B", direction = "out", gender = "", editReason = "Bỏ thông tin thừa" }))
        {
            await Expect.Status(clear, HttpStatusCode.OK);
            var dto = await Json.ReadObjectAsync(clear);
            Assert.Null(dto["dateOfBirth"]);
            Assert.Null(dto["gender"]);
            Assert.Null(dto["note"]);
            Assert.Equal("Bỏ thông tin thừa", (string?)dto["editReason"]);
            Assert.Equal(at, (string?)dto["at"]);
        }
        using (var noReason = await session.PutAsync($"/api/gate/passes/{passId}", new { idNumber = id, fullName = "X", direction = "in", editReason = "  " }))
            await Expect.ValidationError(noReason, "editReason");
        using (var missing = await session.PutAsync("/api/gate/passes/999999999", edit))
            await Expect.Problem(missing, HttpStatusCode.NotFound, "not_found");

        foreach (var (name, code) in new[] { ("sua.chiscan", Rbac.GateScan), ("sua.chixem", "gate.gt_history.view") })
        {
            using var other = await Rbac.UserWithAsync(factory, name, null, code);
            using var put = await other.PutAsync($"/api/gate/passes/{passId}", edit);
            await Expect.Problem(put, HttpStatusCode.Forbidden, "forbidden");
        }

        // v1.25: lịch sử sửa đủ 2 lần, mới trước, có các trường đổi.
        using (var edits = await session.GetAsync($"/api/gate/passes/{passId}/edits"))
        {
            await Expect.Status(edits, HttpStatusCode.OK);
            var list = Json.Objects(await Json.ReadArrayAsync(edits)).ToList();
            Assert.Equal(2, list.Count);
            Assert.Equal("Bỏ thông tin thừa", (string?)list[0]["reason"]);
            Assert.Equal("Chọn nhầm Vào", (string?)list[1]["reason"]);
            Assert.Equal("sua.luot", (string?)list[1]["editedBy"]);
            Assert.Contains("direction: 'in' → 'out'", list[1]["changes"]!.AsArray().Select(c => (string?)c));
        }
        using (var none = await session.GetAsync("/api/gate/passes/999999999/edits"))
            await Expect.Problem(none, HttpStatusCode.NotFound, "not_found");
        using (var scanOnly = await Rbac.UserWithAsync(factory, "sua.lsscan", null, Rbac.GateScan))
        using (var denied = await scanOnly.GetAsync($"/api/gate/passes/{passId}/edits"))
            await Expect.Problem(denied, HttpStatusCode.Forbidden, "forbidden");

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var audit = await admin.Session.GetObjectAsync("/api/admin/audit?action=gate.edit&user=sua.luot");
        var detail = (string?)Json.Objects(audit["items"]).Single(i => ((string?)i["detail"])!.Contains("Chọn nhầm Vào"))["detail"];
        Assert.Contains("direction: 'in' → 'out'", detail);
    }

    [Fact]
    public async Task Edit_with_long_vietnamese_note_is_saved_in_history()
    {
        using var session = await Rbac.UserWithAsync(factory, "sua.dai", null, "gate.gt_history.view", Rbac.GateScan);
        const string id = "079200000888";
        long passId;
        using (var post = await session.PostAsync("/api/gate/passes", Body(idNumber: id, direction: "in")))
            passId = (long)(await Json.ReadObjectAsync(post))["id"]!;
        var edit = new { idNumber = id, fullName = "Đoàn Thị Nhàn", direction = "out", note = new string('ệ', 500), editReason = "Ghi chú đầy đủ" };
        using (var put = await session.PutAsync($"/api/gate/passes/{passId}", edit))
            await Expect.Status(put, HttpStatusCode.OK);
        using var edits = await session.GetAsync($"/api/gate/passes/{passId}/edits");
        var change = Json.Objects(await Json.ReadArrayAsync(edits)).Single()["changes"]!.AsArray().Select(c => (string)c!).Single(c => c.StartsWith("note"));
        Assert.Equal($"note: 'Giao hàng' → '{new string('ệ', 500)}'", change);
    }

    [Fact]
    public async Task History_search_by_name_without_accents_or_part_of_id()
    {
        using var session = await Rbac.UserWithAsync(factory, "tim.ten", null, "gate.gt_history.view", Rbac.GateScan);
        using (var post = await session.PostAsync("/api/gate/passes", Body(idNumber: "079211122233", fullName: "Phạm Thị Tìm Kiếm")))
            await Expect.Status(post, HttpStatusCode.Created);

        foreach (var q in new[] { "tim kiem", "TÌM KIẾM", "11122" })
        {
            var page = await session.GetObjectAsync($"/api/gate/passes?q={Uri.EscapeDataString(q)}");
            Assert.Equal("079211122233", (string?)Assert.Single(Json.Objects(page["items"]))["idNumber"]);
        }
        using (var post = await session.PostAsync("/api/gate/passes", Body(idNumber: "079211122233", fullName: "Phạm Thị Tìm Kiếm", gender: "Nữ", direction: "out")))
            await Expect.Status(post, HttpStatusCode.Created);
        var outs = await session.GetObjectAsync("/api/gate/passes?q=11122&direction=out");
        Assert.Equal("out", (string?)Assert.Single(Json.Objects(outs["items"]))["direction"]);
        var nu = await session.GetObjectAsync($"/api/gate/passes?q=11122&gender={Uri.EscapeDataString("Nữ")}");
        Assert.Equal("Nữ", (string?)Assert.Single(Json.Objects(nu["items"]))["gender"]);
        using (var badDir = await session.GetAsync("/api/gate/passes?direction=x"))
            await Expect.ValidationError(badDir, "direction");
        var none = await session.GetObjectAsync("/api/gate/passes?q=khongtontai");
        Assert.Equal(0, (int?)none["total"]);
        using (var tooLong = await session.GetAsync($"/api/gate/passes?q={new string('a', 101)}"))
            await Expect.ValidationError(tooLong, "q");
    }
}

/// <summary>Thống kê (mục 22.4) trên dữ liệu mẫu ghi thẳng vào DB, DB riêng để insideNow không lẫn lượt của test khác.</summary>
public sealed class GateStatsTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private static DateTimeOffset Vn(int day, int hour, int minute = 0) => new(2026, 1, day, hour, minute, 0, TimeSpan.FromHours(7));

    [Fact]
    public async Task Stats_count_people_inside_and_average_stay()
    {
        await using (var db = await factory.Services.GetRequiredService<IDbContextFactory<GateDbContext>>().CreateDbContextAsync())
        {
            Pass P(string id, string dir, DateTimeOffset at) => new()
            {
                IdNumber = id, FullName = "Người " + id, Direction = dir, At = at.ToUniversalTime(), RecordedBy = "test",
            };
            db.Passes.AddRange(
                P("000000000001", "in", Vn(10, 8)), P("000000000001", "out", Vn(10, 10)),           // ở 120 phút
                P("000000000002", "in", Vn(10, 23, 30)), P("000000000002", "out", Vn(11, 0, 30)),   // ở 60 phút, qua ngày
                P("000000000003", "in", Vn(11, 9)), P("000000000003", "in", Vn(11, 9, 5)),          // in rồi in: in đầu không có cặp
                P("000000000004", "out", Vn(12, 7)),                                                 // chỉ ra
                P("000000000005", "in", Vn(20, 7)));                                                 // ngoài khoảng, vẫn đang ở trong
            await db.SaveChangesAsync();
        }
        using var session = await Rbac.UserWithAsync(factory, "thong.ke", null, "gate.gt_stats.view");

        var stats = await session.GetObjectAsync("/api/gate/stats?from=2026-01-10&to=2026-01-12");

        Assert.Equal(4, (int?)stats["totalIn"]);
        Assert.Equal(3, (int?)stats["totalOut"]);
        Assert.Equal(4, (int?)stats["people"]);
        Assert.Equal(2, (int?)stats["insideNow"]); // 003 và 005
        Assert.Equal(90.0, (double?)stats["avgStayMinutes"]);
        var days = Json.Objects(stats["byDay"]).Select(d => ((string)d["date"]!, (int)d["in"]!, (int)d["out"]!)).ToList();
        Assert.Equal([("2026-01-10", 2, 1), ("2026-01-11", 2, 1), ("2026-01-12", 0, 1)], days);

        var empty = await session.GetObjectAsync("/api/gate/stats?from=2026-02-01&to=2026-02-01");
        Assert.Null((double?)empty["avgStayMinutes"]);
        Assert.Single(Json.Objects(empty["byDay"]));
        var defaults = await session.GetObjectAsync("/api/gate/stats");
        Assert.Equal(30, Json.Objects(defaults["byDay"]).Count());
    }
}

/// <summary>Migration Auth v1.21: đổi 5 mã gate.* cũ thành gt_history/gt_stats, vai trò hệ thống nhận gate.scan, chạy lại không trùng, Down.</summary>
public sealed class GatePermissionMigrationTests : IAsyncLifetime
{
    private const string Before = "20261221090000_GatePermissionsV120";
    private const string Target = "20261221120000_GateCccdV121";

    private static readonly string[] NewCodes = ["gate.gt_history.export", "gate.gt_history.view", "gate.gt_stats.export", "gate.gt_stats.view"];
    private static readonly string[] OldCodes =
        ["gate.gt_containers.export", "gate.gt_containers.view", "gate.gt_summary.view", "gate.gt_trucks.export", "gate.gt_trucks.view"];

    private readonly string _database = TestDatabase.NewName();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private AuthDbContext Auth() => new(new DbContextOptionsBuilder<AuthDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", AuthDbContext.Schema))
        .Options);

    private async Task MigrateAsync(string target)
    {
        await using var db = Auth();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task InsertRoleAsync(string id, bool isSystem, params string[] codes)
    {
        await using var db = Auth();
        var name = $"Vai trò {id}";
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO auth.AspNetRoles (Id, Name, NormalizedName, Description, IsSystem, ConcurrencyStamp)
            VALUES ({id}, {name}, {name.ToUpperInvariant()}, {""}, {isSystem}, {"stamp-" + id})
            """);
        foreach (var code in codes)
            await db.Database.ExecuteSqlAsync($"INSERT INTO auth.AspNetRoleClaims (RoleId, ClaimType, ClaimValue) VALUES ({id}, {"perm"}, {code})");
    }

    private async Task<Dictionary<string, List<string>>> ClaimsAsync()
    {
        await using var db = Auth();
        var rows = await db.RoleClaims.AsNoTracking().Where(c => c.ClaimType == "perm").Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync();
        return rows.GroupBy(r => r.RoleId).ToDictionary(g => g.Key, g => g.Select(r => r.ClaimValue!).Order(StringComparer.Ordinal).ToList());
    }

    private async Task<Dictionary<string, string?>> StampsAsync()
    {
        await using var db = Auth();
        return await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.ConcurrencyStamp);
    }

    [Fact]
    public async Task Old_gate_codes_become_history_and_stats_and_system_roles_get_scan()
    {
        await MigrateAsync(Before);
        await InsertRoleAsync("full", false, ["container.tp_summary.view", .. OldCodes]);
        await InsertRoleAsync("one", false, "gate.gt_trucks.view");                    // 1 mã cũ: nhận đủ 4 mã mới
        await InsertRoleAsync("upper", false, "GATE.GT_TRUCKS.VIEW");                   // khác hoa thường: không phải mã đó (BIN2)
        await InsertRoleAsync("other", false, "roro.rr_summary.view");
        await InsertRoleAsync("sys", true, "admin:users");
        await InsertRoleAsync("sys-has", true, "admin:users", "gate.scan");            // đã có: không chèn trùng, không đổi stamp
        var before = await StampsAsync();

        await MigrateAsync(Target);
        var claims = await ClaimsAsync();
        Assert.Equal(Sorted(["container.tp_summary.view", .. NewCodes]), claims["full"]);
        Assert.Equal(Sorted(NewCodes), claims["one"]);
        Assert.Equal(["GATE.GT_TRUCKS.VIEW"], claims["upper"]);
        Assert.Equal(["roro.rr_summary.view"], claims["other"]);
        Assert.Equal(["admin:users", "gate.scan"], claims["sys"]);
        Assert.Equal(["admin:users", "gate.scan"], claims["sys-has"]);

        var after = await StampsAsync();
        foreach (var changed in new[] { "full", "one", "sys" }) Assert.NotEqual(before[changed], after[changed]);
        foreach (var same in new[] { "upper", "other", "sys-has" }) Assert.Equal(before[same], after[same]);

        // Chạy lại Up: không trùng, không đổi stamp.
        await using (var db = Auth())
            await db.Database.ExecuteSqlAsync($"DELETE FROM auth.__EFMigrationsHistory WHERE MigrationId = {Target}");
        await MigrateAsync(Target);
        Assert.Equal(claims, await ClaimsAsync());
        Assert.Equal(after, await StampsAsync());

        // Down: vai trò có mã mới nhận lại 5 mã cũ; mã mới và gate.scan bị xoá.
        await MigrateAsync(Before);
        var down = await ClaimsAsync();
        Assert.Equal(Sorted(["container.tp_summary.view", .. OldCodes]), down["full"]);
        Assert.Equal(Sorted(OldCodes), down["one"]);
        Assert.Equal(["admin:users"], down["sys"]);
    }

    private static List<string> Sorted(IEnumerable<string> codes) => codes.Order(StringComparer.Ordinal).ToList();
}
