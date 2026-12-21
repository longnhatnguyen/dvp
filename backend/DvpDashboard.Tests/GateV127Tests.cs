using System.Net;
using DvpDashboard.Api.Modules.Gate.Data;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DvpDashboard.Tests;

/// <summary>Contract v1.27 mục 22.6 #10: vào ra nhận CMND (9 hoặc 12 số), lưu loại giấy <c>docType</c>. Dữ liệu giả.</summary>
public sealed class GateDocTypeTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    private static object Body(string idNumber, string? docType, string direction = "in") =>
        new { idNumber, docType, fullName = "Trần Văn C", dateOfBirth = "1985-03-02", gender = "Nam", direction, note = (string?)null };

    private static object BodyWithoutDocType(string idNumber) => new { idNumber, fullName = "Trần Văn C", direction = "in" };

    private async Task<ApiSession> ScannerAsync(string name) =>
        await Rbac.UserWithAsync(factory, name, null, "gate.gt_history.view", Rbac.GateScan);

    [Theory]
    [InlineData("123456789", "CMND")]
    [InlineData("  012345678901  ", "CMND")]
    [InlineData("079200000127", "CCCD")]
    public async Task Post_accepts_cmnd_9_or_12_digits_and_cccd_12(string idNumber, string docType)
    {
        using var session = await ScannerAsync($"dt.ok.{docType.ToLowerInvariant()}{idNumber.Trim().Length}");
        using var post = await session.PostAsync("/api/gate/passes", Body(idNumber, docType));
        await Expect.Status(post, HttpStatusCode.Created);
        var dto = await Json.ReadObjectAsync(post);
        Assert.Equal(idNumber.Trim(), (string?)dto["idNumber"]);
        Assert.Equal(docType, (string?)dto["docType"]);
    }

    public static TheoryData<string, object, string?> InvalidBodies => new()
    {
        { "idNumber", Body("123456789", "CCCD"), "Số CCCD phải gồm đúng 12 chữ số." },
        { "idNumber", Body("123456789", null), "Số CCCD phải gồm đúng 12 chữ số." },
        { "idNumber", Body("1234567890", "CMND"), "Số CMND phải gồm 9 hoặc 12 chữ số." },
        { "idNumber", Body("12345678a", "CMND"), "Số CMND phải gồm 9 hoặc 12 chữ số." },
        { "docType", Body("079200000127", "HOCHIEU"), null },
        { "docType", Body("079200000127", "cmnd"), null },
        { "docType", Body("079200000127", ""), null },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Post_rejects_wrong_number_for_doc_type_and_unknown_doc_type(string field, object body, string? message)
    {
        using var session = await Rbac.UserWithAsync(factory, $"dt.{Guid.NewGuid():N}"[..20], null, Rbac.GateScan);
        using var response = await session.PostAsync("/api/gate/passes", body);
        var problem = await Expect.ValidationError(response, field);
        if (message is not null) Assert.Equal(message, (string?)problem["errors"]![field]![0]);
    }

    [Fact]
    public async Task Post_without_doc_type_saves_cccd()
    {
        using var session = await ScannerAsync("dt.macdinh");
        using var post = await session.PostAsync("/api/gate/passes", BodyWithoutDocType("079200000128"));
        await Expect.Status(post, HttpStatusCode.Created);
        Assert.Equal("CCCD", (string?)(await Json.ReadObjectAsync(post))["docType"]);
    }

    [Fact]
    public async Task Last_and_history_accept_9_digits_and_return_doc_type()
    {
        using var session = await ScannerAsync("dt.tracuu");
        const string cmnd = "031234567";
        using (var post = await session.PostAsync("/api/gate/passes", Body(cmnd, "CMND")))
            await Expect.Status(post, HttpStatusCode.Created);

        var last = await session.GetObjectAsync($"/api/gate/passes/last?idNumber={cmnd}");
        Assert.Equal("in", (string?)last["direction"]);
        Assert.Equal("CMND", (string?)last["docType"]);
        using (var none = await session.GetAsync("/api/gate/passes/last?idNumber=999999999"))
            Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
        using (var bad = await session.GetAsync("/api/gate/passes/last?idNumber=1234567890"))
            await Expect.ValidationError(bad, "idNumber");

        var page = await session.GetObjectAsync($"/api/gate/passes?idNumber={cmnd}");
        var item = Assert.Single(Json.Objects(page["items"]));
        Assert.Equal("CMND", (string?)item["docType"]);
        using (var bad = await session.GetAsync("/api/gate/passes?idNumber=12345678"))
            await Expect.ValidationError(bad, "idNumber");
    }

    [Fact]
    public async Task Put_changing_doc_type_is_in_changes_and_audit()
    {
        using var session = await ScannerAsync("dt.sualoai");
        const string id = "079200000129";
        long passId;
        using (var post = await session.PostAsync("/api/gate/passes", Body(id, null)))
            passId = (long)(await Json.ReadObjectAsync(post))["id"]!;

        var edit = new { idNumber = id, docType = "CMND", fullName = "Trần Văn C", direction = "in", editReason = "Khách đưa CMND 12 số" };
        using (var put = await session.PutAsync($"/api/gate/passes/{passId}", edit))
        {
            await Expect.Status(put, HttpStatusCode.OK);
            Assert.Equal("CMND", (string?)(await Json.ReadObjectAsync(put))["docType"]);
        }
        // Sửa sang CMND rồi đổi số giấy thành 9 số: hợp lệ vì luật số giấy theo loại giấy mới.
        using (var put = await session.PutAsync($"/api/gate/passes/{passId}",
                   new { idNumber = "031234568", docType = "CMND", fullName = "Trần Văn C", direction = "in", editReason = "Số CMND 9 số" }))
            await Expect.Status(put, HttpStatusCode.OK);
        using (var bad = await session.PutAsync($"/api/gate/passes/{passId}",
                   new { idNumber = "031234568", fullName = "Trần Văn C", direction = "in", editReason = "Không gửi loại giấy" }))
            await Expect.ValidationError(bad, "idNumber");

        using (var edits = await session.GetAsync($"/api/gate/passes/{passId}/edits"))
        {
            var list = Json.Objects(await Json.ReadArrayAsync(edits)).ToList();
            Assert.Equal(2, list.Count);
            Assert.Contains("loại giấy: 'CCCD' → 'CMND'", list[1]["changes"]!.AsArray().Select(c => (string?)c));
            Assert.DoesNotContain(list[0]["changes"]!.AsArray(), c => ((string?)c)!.StartsWith("loại giấy"));
        }

        var admin = await AdminApi.LoginAsync(factory);
        using var _ = admin.Session;
        var audit = await admin.Session.GetObjectAsync("/api/admin/audit?action=gate.edit&user=dt.sualoai");
        var detail = (string?)Json.Objects(audit["items"]).Single(i => ((string?)i["detail"])!.Contains("Khách đưa CMND 12 số"))["detail"];
        Assert.Contains("loại giấy: 'CCCD' → 'CMND'", detail);
    }
}

/// <summary>Migration Gate v1.27 <c>GateDocTypeV127</c>: dòng cũ nhận <c>CCCD</c>; Down xoá cột.</summary>
public sealed class GateDocTypeMigrationTests : IAsyncLifetime
{
    private const string Before = "20261221064638_GatePassEditsV125";
    private const string Target = "20261221092327_GateDocTypeV127";

    private readonly string _database = TestDatabase.NewName();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private GateDbContext Gate() => new(new DbContextOptionsBuilder<GateDbContext>()
        .UseSqlServer(TestDatabase.ConnectionString(_database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", GateDbContext.Schema))
        .Options);

    private async Task MigrateAsync(string target)
    {
        await using var db = Gate();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task<bool> HasDocTypeColumnAsync()
    {
        await using var db = Gate();
        return await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM sys.columns WHERE object_id = OBJECT_ID('gate.Passes') AND name = 'DocType'")
            .SingleAsync() == 1;
    }

    [Fact]
    public async Task Existing_rows_become_cccd_and_down_drops_column()
    {
        await MigrateAsync(Before);
        await using (var db = Gate())
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO gate.Passes (IdNumber, FullName, Direction, At, RecordedBy)
                VALUES ({"079200000130"}, {"Lượt cũ"}, {"in"}, {DateTimeOffset.UtcNow}, {"test"})
                """);

        await MigrateAsync(Target);
        await using (var db = Gate())
        {
            var old = await db.Passes.AsNoTracking().SingleAsync();
            Assert.Equal("CCCD", old.DocType);
        }

        await MigrateAsync(Before);
        Assert.False(await HasDocTypeColumnAsync());
    }
}
