using System.Net;
using System.Text.Json.Nodes;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using DvpDashboard.Api.Modules.Operations;
using DvpDashboard.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests;

/// <summary>
/// Dữ liệu giả cho chế độ Hiện tại (contract v1.19 mục 20.4), số tính tay ở từng test. Đồng bộ 01–20/11/2026 rồi đặt giờ lần đồng bộ thành
/// 20/11/2026 10:00 (giờ VN) để <c>asOf</c> cố định. Cont trong bãi chèn thẳng vào bản chép (bộ chép CNTR_DETAILS theo DateOut nên chưa chép
/// cont chưa ra bãi, xem câu hỏi mở v1.19).
/// </summary>
public sealed class OpsLiveFixture : IAsyncLifetime
{
    public TosSyncFactory Factory { get; } = new();

    public async Task InitializeAsync()
    {
        var tos = Factory.Tos;
        // Tàu container A ở cầu: DS 12:00, 13:00, 14:00 (3 lần / 2 giờ), LD 15:00, 16:00 (2 lần / 1 giờ); cả tàu 5 lần / 4 giờ.
        tos.Ship("SHIPA2026", atd: null, berthed: "2026-11-19 08:00", ata: "2026-11-19 06:00", berth: "B1", op: "MSC");
        // Kế hoạch tàu (bổ sung 21/12): dỡ 10, xếp 0 (→ null), ETC 20/11 18:00.
        (tos.Vessels[^1].DisQty, tos.Vessels[^1].LoadQty, tos.Vessels[^1].Etc) = (10, 0, new DateTime(2026, 11, 20, 18, 0, 0));
        foreach (var (hour, job) in new[] { (12, "DS"), (13, "DS"), (14, "DS"), (15, "LD"), (16, "LD") })
            tos.QuayJobs.Add(new FakeQuayJob
            {
                Id = 1000 + hour, Fdate = new DateTime(2026, 11, 19, hour, 0, 0), ShipKey = "SHIPA2026", OprId = "MSC", JobType = job,
                IsoSztp = "22G1", Status = "F", DMethod = hour == 12 ? "TAU-XE" : "TAU-BAI",
            });
        // Tàu B đã rời cầu: không tính.
        tos.Move("2026-11-18", "SHIPB2026", "DS", "2", 4).Ship("SHIPB2026", atd: "2026-11-19 07:00", berthed: "2026-11-17 08:00");
        tos.QuayJobs[^1].Fdate = new DateTime(2026, 11, 18, 18, 0, 0);

        // Tàu RoRo C ở cầu: DS 3 xe ngày 18 (12:00), LD 1 xe ngày 19 (12:00): 4 xe / 24 giờ. Thêm 2 dòng chi tiết chưa làm (chèn sau).
        tos.Ship("SHIPC2026", atd: null, berthed: "2026-11-18 08:00", berth: "B2", op: "HYU");
        var ds = new TosRoroGroup(new DateOnly(2026, 11, 18), "SHIPC2026", "HYU", "DS", "1", 3, 0, 0);
        var ld = new TosRoroGroup(new DateOnly(2026, 11, 19), "SHIPC2026", "HYU", "LD", "3", 1, 0, 0);
        tos.Roro.AddRange([ds, ld]);
        tos.RoroInfo[ds] = new FakeRoroCargoInfo("Toyota", new DateTime(2026, 11, 18, 13, 0, 0), null, "S");
        tos.RoroInfo[ld] = new FakeRoroCargoInfo(null, new DateTime(2026, 11, 17, 9, 0, 0), new DateTime(2026, 11, 19, 12, 0, 0));

        // Xe trong cảng lúc 10:00 ngày 20: 120, 60, 10 phút. Xe đã ra trong ngày 20: 40 và 20 phút (bình quân 30). Tuần (từ 16/11): thêm 60.
        Truck("15C-111.11", new DateTime(2026, 11, 20, 8, 0, 0), null, "C1");
        Truck("15C-222.22", new DateTime(2026, 11, 20, 9, 0, 0), null, "C2");
        Truck("15C-333.33", new DateTime(2026, 11, 20, 9, 50, 0), null, "C3");
        Truck("15C-444.44", new DateTime(2026, 11, 20, 7, 0, 0), new DateTime(2026, 11, 20, 7, 40, 0), "C4");
        Truck("15C-555.55", new DateTime(2026, 11, 19, 23, 50, 0), new DateTime(2026, 11, 20, 0, 10, 0), "C5");
        Truck("15C-666.66", new DateTime(2026, 11, 16, 9, 0, 0), new DateTime(2026, 11, 16, 10, 0, 0), "C6");

        tos.Blocks.Add(new FakeBlock { Name = "A1", Capacity = 8, RfPlugs = 2, IsVirtual = false });
        tos.Blocks.Add(new FakeBlock { Name = "VV", Capacity = 100, IsVirtual = true });
        // Bãi ô tô: 2×4 + 1×2 = 10 xe; khối thiếu số bị bỏ qua.
        var old = new DateTime(2000, 1, 1);
        tos.RawCatalogs[TosRawTables.RoroBlock] =
            [[Guid.NewGuid(), "B1", 2, 4, old], [Guid.NewGuid(), "A", 1, 2, old], [Guid.NewGuid(), "CT", null, null, old]];

        using var admin = new ApiSession(Factory);
        await admin.LoginAsync(Demo.Admin, Factory.DemoPassword);
        using (var sync = await admin.PostAsync("/api/sync/tos", new { from = "2026-11-01", to = "2026-11-20" }))
            await Expect.Status(sync, HttpStatusCode.OK);

        await ExecuteAsync("""
            UPDATE port.SyncRuns SET FinishedAtUtc = '2026-11-20T03:00:00' WHERE Status = 'succeeded';
            INSERT INTO tos.CNTR_DETAILS (ID, DateIn, DateOut, update_time, CntrNo, ISO_SZTP, CARGO_TYPE, OprID, Status, cBlock, CMStatus) VALUES
                (9001, '2026-11-10', NULL, '2000-01-01', 'MSCU0000001', '22G1', 'GP', 'MSC', 'F', 'A1', 'S'),
                (9002, '2026-07-01', NULL, '2000-01-01', 'MSCU0000002', '45R1', 'DR', 'MSC', 'F', 'A1', 'S'),
                (9003, '2026-11-15', NULL, '2000-01-01', 'ONEU0000003', '22G1', 'MT', 'ONE', 'E', 'A1', 'Z'),
                (9004, '2026-11-15', '2026-11-18', '2000-01-01', 'ONEU0000004', '45G1', 'DG', 'ONE', 'F', 'A1', 'S'),
                -- v1.29: có DateIn nhưng CMStatus không phải S, Z thì chưa ở trong bãi.
                (9005, '2026-11-15', NULL, '2000-01-01', 'ONEU0000005', '45G1', 'GP', 'ONE', 'F', 'A1', 'I'),
                (9006, '2026-07-01', NULL, '2000-01-01', 'MSCU0000006', '45G1', 'RF', 'MSC', 'F', 'A1', NULL);
            -- v1.29: nhãn loại hàng theo danh mục; MT cố ý không có trong danh mục.
            INSERT INTO tos.CARGO_TYPE (rowguid, Code, Description) VALUES
                (NEWID(), 'GP', 'General'), (NEWID(), 'DR', 'Reefer & DG'), (NEWID(), 'RF', 'Reefer');
            INSERT INTO tos.RORO_CARGO_DETAILS (rowguid, ShipKey, OprID, CargoClass, Weight, update_time, Manufacturer, DateIn, DateOut, CMStatus) VALUES
                (NEWID(), 'SHIPC2026', 'HYU', '1', 1000, '2000-01-01', 'Toyota', '2026-11-19', NULL, 'S'),
                (NEWID(), 'SHIPC2026', 'HYU', '1', 1000, '2000-01-01', NULL, '2026-11-19', NULL, 'Z'),
                (NEWID(), 'SHIPX2026', 'HYU', '1', 1000, '2000-01-01', 'Kia', '2026-11-19', NULL, 'I'),
                (NEWID(), 'SHIPX2026', 'HYU', '1', 1000, '2000-01-01', 'Kia', '2026-11-19', NULL, NULL);
            """);
        await PutTargetsAsync(admin, new { year = 2026, norms = new { container_bph = 1.4, gate_minutes = 30, roro_uph = 0.1 } });
    }

    private void Truck(string plate, DateTime timeIn, DateTime? timeOut, string cntr) => Factory.Tos.Gates.Add(new FakeGateMove
    {
        RowGuid = Guid.NewGuid(), TimeIn = timeIn, TimeOut = timeOut, TruckNo = plate, CntrNo = cntr, CJMode = "LAYN",
        Block = "A1", Bay = "02", Row = null, Tier = "1", Equipment = "RTG01",
    });

    public static async Task PutTargetsAsync(ApiSession session, object body)
    {
        using var response = await session.PutAsync("/api/targets", body);
        await Expect.Status(response, HttpStatusCode.OK);
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString(Factory.DatabaseName));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql; // hằng trong test
        await command.ExecuteNonQueryAsync();
    }

    public async Task<object?> ScalarAsync(string sql)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString(Factory.DatabaseName));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql; // hằng trong test
        return await command.ExecuteScalarAsync();
    }

    public async Task DisposeAsync() => await Factory.DisposeAsync();
}

/// <summary>Test bắt buộc v1.19 mục 20.7 #2, #3, #4, #6 trên <see cref="OpsLiveFixture"/>.</summary>
public sealed class OpsLiveTests(OpsLiveFixture fixture) : IClassFixture<OpsLiveFixture>
{
    private static double? Num(JsonNode? n) => (double?)n;

    private static double? Kpi(JsonObject live, string code) => Num(Json.Kpi(live, code)["value"]);

    private static JsonObject Report(JsonObject live, string id) => Json.Objects(live["reports"]).Single(r => (string?)r["id"] == id);

    private static List<double?> Series(JsonObject report, string name) =>
        Json.Objects(report["series"]).Single(s => (string?)s["name"] == name)["data"]!.AsArray().Select(Num).ToList();

    private async Task<JsonObject> LiveAsBgdAsync(string tab)
    {
        using var bgd = new ApiSession(fixture.Factory);
        await bgd.LoginAsync(Demo.Bgd, fixture.Factory.DemoPassword);
        return await bgd.GetObjectAsync($"/api/live/{tab}");
    }

    /// <summary>#4: số Hiện tại container trên dữ liệu giả, tính tay.</summary>
    [Fact]
    public async Task Container_now_numbers_match_hand_calculation()
    {
        var live = await LiveAsBgdAsync("opc_now");
        Assert.Equal("2026-11-20T10:00:00+07:00", (string?)live["asOf"]);

        Assert.Equal(1.5, Kpi(live, "now_disch_bph"));
        Assert.Equal(2.0, Kpi(live, "now_load_bph"));
        Assert.Equal(1.25, Kpi(live, "now_bph"));
        Assert.Equal(30, Kpi(live, "now_truck_minutes"));
        var bph = Json.Kpi(live, "now_bph");
        Assert.Equal(1.4, Num(bph["target"]));
        Assert.Equal("Định mức", (string?)bph["targetLabel"]);
        Assert.Null(bph["previous"]);

        var vessel = Json.Objects(live["vessels"]).Single();
        Assert.Equal("SHIPA2026", (string?)vessel["shipKey"]);
        Assert.Equal(3, (int?)vessel["discharged"]);
        Assert.Equal(2, (int?)vessel["loaded"]);
        Assert.Null(vessel["total"]);
        Assert.Null(vessel["remaining"]);
        Assert.Equal(1.25, Num(vessel["productivity"]));
        Assert.Equal("slow", (string?)vessel["status"]);
        Assert.Equal(10, (int?)vessel["dischargePlan"]);
        Assert.Null(vessel["loadPlan"]);
        Assert.Equal("2026-11-20T11:00:00Z", (string?)vessel["etc"]);

        var trucks = live["trucks"]!.AsObject();
        Assert.Equal(30, Num(trucks["thresholdMinutes"]));
        Assert.Equal(2, (int?)trucks["total"]);
        Assert.True((bool)trucks["showPlate"]!);
        var rows = Json.Objects(trucks["rows"]).ToList();
        Assert.Equal([120, 60], rows.Select(r => (int)r["minutes"]!));
        Assert.Equal("15C-111.11", (string?)rows[0]["truckNo"]);
        Assert.Equal("A1-02-1", (string?)rows[0]["location"]);
        Assert.Equal("LAYN", (string?)rows[0]["operation"]);

        var gate = Report(live, "opc_now_compare_gate");
        Assert.Equal([30, 40, 40, 40, 40], Series(gate, "Giá trị"));
        Assert.Equal(1.25, Series(Report(live, "opc_now_compare_bph"), "Giá trị")[0]);

        var occupancy = Report(live, "opc_now_occupancy");
        Assert.Equal("gauge", (string?)occupancy["kind"]);
        Assert.Equal(50, Series(occupancy, "Lấp đầy")[0]);      // 4 TEU / 8
        Assert.Equal(4, Series(occupancy, "TEU trong bãi")[0]);
        Assert.Equal(3, Series(occupancy, "Số cont")[0]);
        Assert.Equal(1, Series(occupancy, "Cont quá 90 ngày")[0]);

        var type = Report(live, "opc_now_stock_type");
        Assert.Equal("hbar", (string?)type["kind"]);
        Assert.Equal(["DR · Reefer & DG", "GP · General", "MT"], Json.Strings(type["categories"]));
        Assert.Equal([1, 1, 1], Series(type, "Giá trị"));
        Assert.Equal([2, 1, 1], Series(type, "TEU"));
        Assert.Equal("table", (string?)Json.Objects(type["series"]).Single(s => (string?)s["name"] == "TEU")["role"]);

        var line = Report(live, "opc_now_stock_line");
        Assert.Equal(["MSC", "ONE"], Json.Strings(line["categories"]));
        Assert.Equal([2, 1], Series(line, "Giá trị"));
    }

    /// <summary>#4: tàu RoRo total/remaining, năng suất, bãi ô tô.</summary>
    [Fact]
    public async Task Roro_now_numbers_match_hand_calculation()
    {
        var live = await LiveAsBgdAsync("opr_now");
        Assert.Equal(4.0 / 24, Kpi(live, "now_uph")!.Value, 4);
        Assert.Equal(5, Kpi(live, "now_yard_units"));
        Assert.Null(live["trucks"]);

        var vessel = Json.Objects(live["vessels"]).Single();
        Assert.Equal("SHIPC2026", (string?)vessel["shipKey"]);
        Assert.Equal(6, (int?)vessel["total"]);
        Assert.Equal(3, (int?)vessel["discharged"]);
        Assert.Equal(1, (int?)vessel["loaded"]);
        Assert.Equal(2, (int?)vessel["remaining"]);
        Assert.Equal("ok", (string?)vessel["status"]);
        Assert.Equal(5, (int?)vessel["dischargePlan"]); // CargoClass 1: 3 xe đã dỡ + 2 dòng chưa làm
        Assert.Equal(1, (int?)vessel["loadPlan"]);      // CargoClass 3
        Assert.Null(vessel["etc"]);

        Assert.Equal(50, Series(Report(live, "opr_now_occupancy"), "Lấp đầy")[0]);
        Assert.Equal(10, Series(Report(live, "opr_now_occupancy"), "Sức chứa")[0]);
        var maker = Report(live, "opr_now_stock_maker");
        Assert.Equal(["Toyota", "Chưa rõ"], Json.Strings(maker["categories"]));
        Assert.Equal([4, 1], Series(maker, "Giá trị"));
    }

    /// <summary>#2, #3: khối thiếu mã không có trong response; thiếu màn 403 forbidden_tab; không có opc.scope.plate thì không có biển số.</summary>
    [Fact]
    public async Task Blocks_follow_permissions_and_plates_need_the_plate_code()
    {
        using var narrow = await Rbac.UserWithAsync(fixture.Factory, "dh.hep", null, "opc.now_summary.view", "opc.now_trucks.view", "opc.pd_plan.view");
        var live = await narrow.GetObjectAsync("/api/live/opc_now");
        Assert.Equal(["now_disch_bph", "now_load_bph", "now_bph", "now_truck_minutes"], Json.KpiCodes(live));
        Assert.Null(live["vessels"]);
        Assert.Empty(Json.ReportIds(live));
        var trucks = live["trucks"]!.AsObject();
        Assert.False((bool)trucks["showPlate"]!);
        Assert.All(Json.Objects(trucks["rows"]), r => Assert.Null(r["truckNo"]));
        Assert.DoesNotContain("15C-", live.ToJsonString(), StringComparison.Ordinal);

        var period = await narrow.GetObjectAsync("/api/dashboard/opc_period?periodType=month&year=2026&index=11");
        Assert.Empty(Json.KpiCodes(period));
        Assert.Equal(["opc_pd_plan"], Json.ReportIds(period));
        Assert.Equal(["view"], Json.Strings(Json.Objects(period["reports"]).Single()["actions"]));

        using (var opr = await narrow.GetAsync("/api/live/opr_now"))
            await Expect.Problem(opr, HttpStatusCode.Forbidden, "forbidden_tab");
        using (var oprPeriod = await narrow.GetAsync("/api/dashboard/opr_period?periodType=month&year=2026&index=11"))
            await Expect.Problem(oprPeriod, HttpStatusCode.Forbidden, "forbidden_tab");
        using (var unknown = await narrow.GetAsync("/api/live/opc_xyz"))
            await Expect.Status(unknown, HttpStatusCode.NotFound);

        using var plate = await Rbac.UserWithAsync(fixture.Factory, "dh.bienso", null, "opc.now_trucks.view", "opc.scope.plate");
        var withPlate = await plate.GetObjectAsync("/api/live/opc_now");
        Assert.Empty(Json.KpiCodes(withPlate));
        Assert.True((bool)withPlate["trucks"]!["showPlate"]!);
        Assert.Equal("15C-111.11", (string?)Json.Objects(withPlate["trucks"]!["rows"]).First()["truckNo"]);
    }

    /// <summary>
    /// Bộ nhớ tạm (mục 20.4, chốt 21/12): lần 2 không tính lại; đổi lastSyncAt hoặc lưu kế hoạch thì tính lại; nhiều request đồng thời chỉ
    /// tính 1 lần; người có biển số gọi ngay trước không làm lộ biển số/khối cho người sau (bộ nhớ giữ số chưa lọc).
    /// </summary>
    [Fact]
    public async Task Live_numbers_are_cached_per_sync_and_targets_and_filtered_per_viewer()
    {
        var live = fixture.Factory.Services.GetRequiredService<LiveService>();
        using var bgd = new ApiSession(fixture.Factory);
        await bgd.LoginAsync(Demo.Bgd, fixture.Factory.DemoPassword);
        await bgd.GetObjectAsync("/api/live/opc_now");
        var before = live.Computations;
        await bgd.GetObjectAsync("/api/live/opc_now");
        Assert.Equal(before, live.Computations);

        // Người có biển số và mọi khối gọi trước, người hẹp gọi ngay sau trên cùng bản tính.
        using var plate = await Rbac.UserWithAsync(fixture.Factory, "dh.cache.bienso", null, "opc.now_trucks.view", "opc.scope.plate", "opc.now_vessels.view");
        using var narrow = await Rbac.UserWithAsync(fixture.Factory, "dh.cache.hep", null, "opc.now_trucks.view");
        Assert.Contains("15C-111.11", (await plate.GetObjectAsync("/api/live/opc_now")).ToJsonString(), StringComparison.Ordinal);
        var narrowLive = await narrow.GetObjectAsync("/api/live/opc_now");
        Assert.DoesNotContain("15C-", narrowLive.ToJsonString(), StringComparison.Ordinal);
        Assert.Null(narrowLive["vessels"]);
        Assert.Empty(Json.KpiCodes(narrowLive));
        Assert.Contains("15C-111.11", (await plate.GetObjectAsync("/api/live/opc_now")).ToJsonString(), StringComparison.Ordinal);
        Assert.Equal(before, live.Computations);

        // Lưu kế hoạch/định mức → tính lại 1 lần.
        using var admin = new ApiSession(fixture.Factory);
        await admin.LoginAsync(Demo.Admin, fixture.Factory.DemoPassword);
        await OpsLiveFixture.PutTargetsAsync(admin, new { year = 2026, norms = new { gate_minutes = 30 } });
        await bgd.GetObjectAsync("/api/live/opc_now");
        Assert.Equal(before + 1, live.Computations);

        // Đổi mốc đồng bộ → tính lại, asOf mới.
        try
        {
            await fixture.ExecuteAsync("UPDATE port.SyncRuns SET FinishedAtUtc = '2026-11-20T03:05:00' WHERE Status = 'succeeded';");
            Assert.Equal("2026-11-20T10:05:00+07:00", (string?)(await bgd.GetObjectAsync("/api/live/opc_now"))["asOf"]);
            Assert.Equal(before + 2, live.Computations);
        }
        finally
        {
            await fixture.ExecuteAsync("UPDATE port.SyncRuns SET FinishedAtUtc = '2026-11-20T03:00:00' WHERE Status = 'succeeded';");
        }

        // Bộ nhớ trống, 8 request đồng thời: tính đúng 1 lần.
        live.TargetsChanged();
        var start = live.Computations;
        var all = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => bgd.GetObjectAsync("/api/live/opc_now")));
        Assert.Equal(start + 1, live.Computations);
        Assert.All(all, r => Assert.Equal("2026-11-20T10:00:00+07:00", (string?)r["asOf"]));
    }

    /// <summary>#6: PUT /api/targets: thiếu quyền 403, thiếu XSRF 400, số sai 400 theo khoá, ghi nhật ký, số Điều hành đổi ngay.</summary>
    [Fact]
    public async Task Put_targets_checks_permission_xsrf_values_audits_and_applies_immediately()
    {
        using var bgd = new ApiSession(fixture.Factory);
        await bgd.LoginAsync(Demo.Bgd, fixture.Factory.DemoPassword);
        using (var forbidden = await bgd.PutAsync("/api/targets", new { year = 2026, norms = new { gate_minutes = 50 } }))
            await Expect.Status(forbidden, HttpStatusCode.Forbidden);

        using var admin = new ApiSession(fixture.Factory);
        await admin.LoginAsync(Demo.Admin, fixture.Factory.DemoPassword);
        using (var noXsrf = await admin.SendAsync(HttpMethod.Put, "/api/targets", new { year = 2026, norms = new { gate_minutes = 50 } }, withXsrf: false))
            await Expect.Status(noXsrf, HttpStatusCode.BadRequest);

        using (var invalid = await admin.PutAsync("/api/targets", new
               {
                   year = 2026,
                   plans = new Dictionary<string, object?[]> { ["container_teu_plan"] = new object?[11], ["unknown_plan"] = new object?[12] },
                   norms = new Dictionary<string, object?> { ["container_bph"] = -1, ["roro_uph"] = 1.234, ["gate_minutes"] = 10_000_001 },
               }))
        {
            await Expect.Status(invalid, HttpStatusCode.BadRequest);
            var errors = (await Json.ReadObjectAsync(invalid))["errors"]!.AsObject();
            Assert.Equal(["container_teu_plan", "unknown_plan", "container_bph", "roro_uph", "gate_minutes"], errors.Select(e => e.Key));
        }
        using (var badYear = await admin.PutAsync("/api/targets", new { year = 2019 }))
            await Expect.Status(badYear, HttpStatusCode.BadRequest);

        Assert.Equal(2, (await bgd.GetObjectAsync("/api/live/opc_now"))["trucks"]!["rows"]!.AsArray().Count); // chuẩn 30 phút: 120, 60
        await OpsLiveFixture.PutTargetsAsync(admin, new { year = 2026, norms = new { gate_minutes = 90 } });
        try
        {
            var live = await bgd.GetObjectAsync("/api/live/opc_now");
            Assert.Equal(90, Num(Json.Kpi(live, "now_truck_minutes")["target"]));
            Assert.Equal([120], Json.Objects(live["trucks"]!["rows"]).Select(r => (int)r["minutes"]!)); // ≥ 90 phút
            var got = await admin.GetObjectAsync("/api/targets?year=2026");
            Assert.Equal(90, Num(got["norms"]!["gate_minutes"]));
            Assert.Equal(12, got["plans"]!["container_teu_plan"]!.AsArray().Count);
            Assert.Equal(Demo.Admin, (string?)got["updatedBy"]);

            var detail = (string?)await fixture.ScalarAsync(
                "SELECT TOP 1 Detail FROM auth.AuditEntries WHERE Action = 'targets.update' ORDER BY Id DESC");
            Assert.Equal("Năm 2026: Chuẩn thời gian xe qua cảng (phút): 30 → 90", detail);
        }
        finally
        {
            await OpsLiveFixture.PutTargetsAsync(admin, new { year = 2026, norms = new { gate_minutes = 30 } });
        }
    }
}
