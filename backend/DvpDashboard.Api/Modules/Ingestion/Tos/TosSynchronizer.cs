using System.Data;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DvpDashboard.Api.Modules.Ingestion.Tos;

/// <summary>Kết quả 1 lần gọi đồng bộ: lần chạy đã kết thúc (thành công hoặc lỗi), hoặc bị từ chối vì đang có lần khác chạy.</summary>
public sealed record SyncOutcome(SyncRun? Run)
{
    public static readonly SyncOutcome Busy = new((SyncRun?)null);
    public bool IsBusy => Run is null;
}

/// <summary>
/// Đồng bộ số TOS về DB dashboard (contract mục 12.1, v1.14): chép dòng thô của 6 bảng TOS về schema <c>tos</c> (<see cref="TosRawCopy"/>),
/// rồi tính lại từ bản chép sản lượng container, RoRo, chuyến tàu, cổng, lưu bãi (<see cref="LocalFacts"/>). Doanh thu, chấm công thôi đồng bộ.
/// <list type="bullet">
/// <item>Không chạy song song: khoá ứng dụng của SQL Server (<c>sp_getapplock</c>) trên DB dashboard, giữ bằng 1 kết nối riêng suốt lần chạy.
/// Đúng cả khi nhiều máy chủ dùng chung DB, và tự nhả khi tiến trình chết (khác cờ "running" trong bảng, sẽ kẹt mãi).</item>
/// <item>Idempotent: trong 1 transaction, thay bản chép thô của khoảng, xoá mọi dòng tổng hợp của các ngày phải tính lại rồi chèn số mới.
/// Chạy lại cùng khoảng ra đúng số cũ; lỗi giữa chừng thì rollback, bản chép và số cũ còn nguyên.</item>
/// <item>Kỳ ghi nhận sửa tay (<see cref="VesselVisit.ManualPeriod"/>) không bao giờ bị ghi đè.</item>
/// </list>
/// </summary>
public sealed class TosSynchronizer(
    IDbContextFactory<PortDbContext> factory, TosRawCopy copier, SyncedFactSource facts, IConfiguration config, TimeProvider time,
    ILogger<TosSynchronizer> logger)
{
    private const string LockResource = "DvpDashboard.TosSync";

    /// <param name="stillDue">
    /// Kiểm lại sau khi đã giữ khoá; false thì không chạy, trả <see cref="SyncOutcome.Busy"/>. Lịch tự động dùng để 2 máy chủ cùng thấy
    /// "đến hạn" không chạy 2 lần liên tiếp: máy sau lấy được khoá khi máy trước đã xong, nhưng lúc đó lần chạy mới đã làm hết hạn.
    /// </param>
    public async Task<SyncOutcome> RunAsync(DateOnly from, DateOnly to, string requestedBy, CancellationToken ct,
        Func<CancellationToken, Task<bool>>? stillDue = null)
    {
        await using var lockConnection = new SqlConnection(DashboardConnection.Get(config));
        await lockConnection.OpenAsync(ct);
        if (!await TryLockAsync(lockConnection, ct)) return SyncOutcome.Busy;
        try
        {
            if (stillDue is not null && !await stillDue(ct)) return SyncOutcome.Busy;
            var run = await RunLockedAsync(from, to, requestedBy, ct);
            if (run.Status == SyncRun.Succeeded) await RefreshReportingEndAsync();
            return new SyncOutcome(run);
        }
        finally
        {
            // Đóng kết nối cũng nhả khoá (khoá thuộc phiên); nhả tường minh để kết nối trả về pool không còn giữ gì.
            await ReleaseAsync(lockConnection);
        }
    }

    private async Task<SyncRun> RunLockedAsync(DateOnly from, DateOnly to, string requestedBy, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var startedAt = time.GetUtcNow().UtcDateTime;
        // Đọc trước khi thêm dòng "running" của lần này; dòng running cũ còn sót không bao giờ là "succeeded".
        var lastTo = await db.SyncRuns.Where(r => r.Status == SyncRun.Succeeded).MaxAsync(r => (DateOnly?)r.To, ct);

        // Đang giữ khoá nên không lần nào khác thật sự chạy: dòng "running" còn lại là của lần bị ngắt (máy chủ tắt giữa chừng).
        await db.SyncRuns.Where(r => r.Status == SyncRun.Running).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.Status, SyncRun.Failed)
            .SetProperty(r => r.FinishedAtUtc, startedAt)
            .SetProperty(r => r.Error, "Bị ngắt giữa chừng: máy chủ dừng khi đang đồng bộ."), ct);

        // Ghi dòng lịch sử trước, ngoài transaction số liệu: lỗi ở bước sau vẫn còn dấu vết.
        var run = new SyncRun { StartedAtUtc = startedAt, From = from, To = to, RequestedBy = requestedBy, Status = SyncRun.Running };
        db.SyncRuns.Add(run);
        await db.SaveChangesAsync(ct);

        try
        {
            // Bảng tạm của bước chép sống theo phiên: giữ 1 kết nối mở suốt lần chạy (EF không tự đóng khi đã mở tay).
            await db.Database.OpenConnectionAsync(ct);
            var connection = (SqlConnection)db.Database.GetDbConnection();
            // Đọc TOS trước khi mở transaction: phần chậm nhất (mạng, TOS) không giữ khoá trên bảng dashboard.
            var staged = await copier.StageAsync(connection, from, to, lastTo, ct);

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var sqlTx = (SqlTransaction)tx.GetDbTransaction();
            var changedShips = await TosRawCopy.ApplyAsync(connection, sqlTx, staged, ct);
            var containers = MergeContainers(await LocalFacts.ContainersAsync(connection, sqlTx, from, to, ct));
            var roro = MergeRoro(await LocalFacts.RoroAsync(connection, sqlTx, from, to, ct));
            var gates = (await LocalFacts.GatesAsync(connection, sqlTx, from, to, ct))
                .Select(g => new GateDaily { Day = g.Day, Trucks = g.Trucks, Minutes = g.Minutes }).ToList();
            var dwell = (await LocalFacts.DwellAsync(connection, sqlTx, from, to, ct))
                .Select(d => new DwellDaily { Day = d.Day, Containers = d.Containers, Days = d.Days }).ToList();
            // Chuyến tính lại: có tác nghiệp trong số vừa gom, hoặc có lịch tàu, chi tiết hàng RoRo đổi (ATD nhập muộn ngoài khoảng).
            var ships = containers.Select(c => c.ShipKey).Concat(roro.Select(r => r.ShipKey)).Concat(changedShips.Select(Key))
                .Where(k => k.Length > 0).ToHashSet(StringComparer.Ordinal);
            var vessels = await LocalFacts.VesselsAsync(connection, sqlTx, ships, ct);

            await LocalFacts.DeleteDaysAsync(connection, sqlTx, from, to, ct);
            var vesselRows = await UpsertVesselsAsync(db, vessels, containers, roro, to, ct);
            db.ContainerDaily.AddRange(containers);
            db.RoroDaily.AddRange(roro);
            db.GateDaily.AddRange(gates);
            db.DwellDaily.AddRange(dwell);

            run.Status = SyncRun.Succeeded;
            run.FinishedAtUtc = time.GetUtcNow().UtcDateTime;
            run.ContainerRows = containers.Count;
            run.RoroRows = roro.Count;
            run.VesselRows = vesselRows;
            run.GateRows = gates.Count;
            run.DwellRows = dwell.Count;
            // Doanh thu, chấm công thôi đồng bộ (contract v1.14): bảng giữ nguyên số đã có, trường giữ cho FE cũ.
            run.RevenueRows = 0;
            run.StaffRows = 0;
            // Dòng lịch sử chuyển "succeeded" trong cùng transaction với bản chép và số liệu: thấy thành công nghĩa là số đã có đủ.
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return run;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Đồng bộ TOS {From}–{To} lỗi", from, to);
            db.ChangeTracker.Clear();
            var finishedAt = time.GetUtcNow().UtcDateTime;
            var error = SafeError(ex);
            // Không theo ct: ct có thể chính là lý do lỗi, mà dòng lịch sử vẫn phải ghi được.
            await db.SyncRuns.Where(r => r.Id == run.Id).ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, SyncRun.Failed)
                .SetProperty(r => r.FinishedAtUtc, finishedAt)
                .SetProperty(r => r.Error, error), CancellationToken.None);
            run.Status = SyncRun.Failed;
            run.FinishedAtUtc = finishedAt;
            run.Error = error;
            return run;
        }
    }

    /// <summary>
    /// Cập nhật chuyến từ TOS. Chỉ ghi trường lịch và <see cref="VesselVisit.DefaultPeriod"/>; không đụng <c>Manual*</c>.
    /// Chuyến không có trong VESSEL_SCHEDULE vẫn có dòng (trường lịch null), kỳ mặc định theo tác nghiệp cuối.
    /// </summary>
    private static async Task<int> UpsertVesselsAsync(PortDbContext db, IReadOnlyList<TosVessel> vessels,
        List<ContainerDaily> containers, List<RoroDaily> roro, DateOnly to, CancellationToken ct)
    {
        var lastWorkDate = containers.Select(c => (c.ShipKey, c.WorkDate)).Concat(roro.Select(r => (r.ShipKey, r.WorkDate)))
            .GroupBy(x => x.ShipKey).ToDictionary(g => g.Key, g => g.Max(x => x.WorkDate));
        var incoming = vessels
            .Select(v => v with { ShipKey = Key(v.ShipKey) })
            .Where(v => v.ShipKey.Length > 0)
            .GroupBy(v => v.ShipKey).Select(g => g.First())
            .ToList();
        var keys = incoming.Select(v => v.ShipKey).ToList();
        // Context mặc định NoTracking (PortDatabase): phải theo dõi thì mới lưu được thay đổi.
        var existing = await db.VesselVisits.AsTracking().Where(v => keys.Contains(v.ShipKey)).ToDictionaryAsync(v => v.ShipKey, ct);

        foreach (var v in incoming)
        {
            if (!existing.TryGetValue(v.ShipKey, out var visit))
            {
                visit = new VesselVisit { ShipKey = v.ShipKey };
                db.VesselVisits.Add(visit);
            }
            visit.ShipId = v.ShipId;
            visit.ShipYear = v.ShipYear;
            visit.ShipVoy = v.ShipVoy;
            visit.Operator = v.Operator;
            visit.Berth = v.Berth;
            visit.Ata = v.Ata;
            visit.BerthDate = v.BerthDate;
            visit.Atd = v.Atd;
            visit.LastWork = v.LastWork;
            visit.DefaultPeriod = TosRules.DefaultPeriod(v.Atd, v.LastWork, lastWorkDate.GetValueOrDefault(v.ShipKey, to));
        }
        return incoming.Count;
    }

    /// <summary>
    /// Đổi nhóm của TOS ra dòng lưu, gộp các nhóm chỉ khác hoa/thường hoặc khoảng trắng cuối (collation của TOS coi là một,
    /// nhưng gộp lại ở đây để khoá duy nhất bên DB dashboard không bao giờ vỡ). TEU tính theo <see cref="TosRules.TeuPerBox"/>.
    /// </summary>
    public static List<ContainerDaily> MergeContainers(IEnumerable<TosContainerGroup> groups) => groups
        .GroupBy(g => (g.WorkDate, ShipKey: Key(g.ShipKey), Operator: Key(g.Operator), JobType: Key(g.JobType),
            CargoClass: Key(g.CargoClass), FullEmpty: Key(g.FullEmpty), Size: Key(g.Size)))
        .Select(g =>
        {
            var boxes = g.Sum(x => x.Boxes);
            return new ContainerDaily
            {
                WorkDate = g.Key.WorkDate, WorkMonth = TosRules.MonthOf(g.Key.WorkDate), ShipKey = g.Key.ShipKey,
                Operator = g.Key.Operator, JobType = g.Key.JobType, CargoClass = g.Key.CargoClass, FullEmpty = g.Key.FullEmpty,
                Size = g.Key.Size, Boxes = boxes, Teu = boxes * TosRules.TeuPerBox(g.Key.Size),
            };
        })
        .ToList();

    public static List<RoroDaily> MergeRoro(IEnumerable<TosRoroGroup> groups) => groups
        .GroupBy(g => (g.WorkDate, ShipKey: Key(g.ShipKey), Operator: Key(g.Operator), JobType: Key(g.JobType), CargoClass: Key(g.CargoClass)))
        .Select(g => new RoroDaily
        {
            WorkDate = g.Key.WorkDate, WorkMonth = TosRules.MonthOf(g.Key.WorkDate), ShipKey = g.Key.ShipKey,
            Operator = g.Key.Operator, JobType = g.Key.JobType, CargoClass = g.Key.CargoClass,
            Units = g.Sum(x => x.Units),
            Tonnes = TosRules.RoroTonnes(g.Sum(x => x.TonnesPart), g.Sum(x => x.KgPart)),
        })
        .ToList();

    private static string Key(string? value) => (value ?? "").Trim().ToUpperInvariant();

    /// <summary>
    /// Lỗi ghi vào lịch sử và nhật ký (contract v1.5, mục 12.1): chỉ loại lỗi và mã lỗi. Message của SqlException có thể chứa
    /// tên đăng nhập, máy chủ, bảng, cột; người có quyền data.sync không cần thấy. Chi tiết đầy đủ đã ghi vào ILogger.
    /// </summary>
    public static string SafeError(Exception ex)
    {
        if (ex is OperationCanceledException) return "Quá thời gian chờ khi đồng bộ.";
        if (ex is TosNotConfiguredException) return "Chưa cấu hình kết nối TOS.";
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is SqlException sql) return $"Lỗi SQL Server (mã {sql.Number}).";
        return $"Lỗi {ex.GetType().Name}.";
    }

    /// <summary>Cập nhật ngày cuối có dữ liệu. Số đã commit: lỗi ở đây chỉ ghi log, không làm lần chạy thành lỗi.</summary>
    private async Task RefreshReportingEndAsync()
    {
        try
        {
            await facts.RefreshAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Không cập nhật được ngày cuối đã đồng bộ TOS");
        }
    }

    /// <summary>Lấy khoá ngay hoặc thôi (timeout 0). Trả về &lt; 0 nghĩa là đang có người giữ.</summary>
    private static async Task<bool> TryLockAsync(SqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "sp_getapplock";
        command.CommandType = CommandType.StoredProcedure;
        command.Parameters.AddWithValue("@Resource", LockResource);
        command.Parameters.AddWithValue("@LockMode", "Exclusive");
        command.Parameters.AddWithValue("@LockOwner", "Session");
        command.Parameters.AddWithValue("@LockTimeout", 0);
        var result = command.Parameters.Add(new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.ReturnValue });
        await command.ExecuteNonQueryAsync(ct);
        return (int)result.Value >= 0;
    }

    private async Task ReleaseAsync(SqlConnection connection)
    {
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "sp_releaseapplock";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.AddWithValue("@Resource", LockResource);
            command.Parameters.AddWithValue("@LockOwner", "Session");
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
        catch (SqlException ex)
        {
            // Kết nối hỏng thì khoá đã mất theo phiên; không làm hỏng kết quả của lần chạy.
            logger.LogWarning(ex, "Không nhả được khoá đồng bộ TOS");
        }
    }
}
