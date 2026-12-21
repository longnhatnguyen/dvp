using DvpDashboard.Api.Modules.Gate.Contracts;
using DvpDashboard.Api.Modules.Gate.Data;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Gate;

/// <summary>
/// Quản lý vào ra (contract v1.21 mục 22): bảo vệ ghi lượt người vào/ra cửa bằng CCCD, tra lịch sử, thống kê. Sở hữu
/// <see cref="GateDbContext"/> (schema <c>gate</c>). Độc lập TOS và biển số xe.
/// </summary>
public static class GateModule
{
    private static readonly SortField[] Sorts = [new("at", DescendingByDefault: true)];

    // Mã view của 2 nút ở PermissionCatalog (màn gate). Đổi tên nút ở danh mục thì đổi ở đây; test GateCccdTests bắt nếu lệch.
    public const string HistoryView = "gate.gt_history.view";
    public const string StatsView = "gate.gt_stats.view";

    public static IServiceCollection AddGateModule(this IServiceCollection services)
    {
        // Đọc chuỗi kết nối lúc tạo context đầu tiên, không lúc đăng ký, để cấu hình ghi đè của test có hiệu lực (như PortDbContext).
        services.AddPooledDbContextFactory<GateDbContext>((sp, o) =>
            o.UseSqlServer(DashboardConnection.Get(sp.GetRequiredService<IConfiguration>()),
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", GateDbContext.Schema)));
        services.AddSingleton<GateStore>();
        return services;
    }

    public static RouteGroupBuilder MapGateEndpoints(this RouteGroupBuilder api)
    {
        var gate = api.MapGroup("/gate").RequireRateLimiting(RateLimits.Api);

        // Ghi 1 lượt. Không chống trùng: mỗi POST là 1 lượt (mục 22.4). Giờ là giờ server, người ghi là người trong phiên.
        gate.MapPost("/passes", async (PassRequest? body, HttpContext http, GateStore store, TimeProvider time) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (GateRules.Validate(body, time, errors) is not { } pass) return ApiProblem.Validation(errors);
            pass.At = time.GetUtcNow().ToUniversalTime();
            pass.RecordedBy = AuditLog.Actor(http);
            // Không theo RequestAborted: client ngắt giữa chừng thì lượt đã gửi vẫn được lưu trọn, không nửa vời.
            var saved = await store.AddAsync(pass, CancellationToken.None);
            return Results.Created($"/api/gate/passes/{saved.Id}", GateRules.Dto(saved));
        }).RequirePermission(Permissions.GateScan);

        // Sửa 1 lượt (v1.24): cần CẢ gate.scan VÀ xem lịch sử (2 filter nối nhau = AND). Không đổi At, RecordedBy.
        // Ghi lại cùng body thì kết quả dữ liệu như nhau (idempotent về nội dung), chỉ EditedAt và nhật ký thêm dòng.
        gate.MapPut("/passes/{id:long}", async (long id, PassEditRequest? body, HttpContext http, GateStore store, AuditLog audit, TimeProvider time) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (GateRules.ValidateEdit(body, time, errors) is not { } edit) return ApiProblem.Validation(errors);
            var actor = AuditLog.Actor(http);
            // Không theo RequestAborted như POST: đã lưu thì phải ghi được nhật ký.
            if (await store.UpdateAsync(id, edit.Pass, edit.Reason, actor, time.GetUtcNow().ToUniversalTime(), CancellationToken.None) is not { } r)
                return ApiProblem.NotFound();
            var changes = GateRules.Changes(r.Before, r.After);
            await audit.WriteAsync(http, "gate.edit", actor,
                $"Sửa lượt {id} ({r.After.DocType} {r.After.IdNumber}): {(changes.Count == 0 ? "không đổi trường nào" : string.Join("; ", changes))}. Lý do: {edit.Reason}");
            return Results.Ok(GateRules.Dto(r.After));
        }).RequirePermission(Permissions.GateScan).RequirePermission(HistoryView);

        // v1.25: lịch sử sửa của 1 lượt, mới trước.
        gate.MapGet("/passes/{id:long}/edits", async (long id, GateStore store, CancellationToken ct) =>
            await store.EditsAsync(id, ct) is { } edits ? Results.Ok(edits) : ApiProblem.NotFound())
            .RequirePermission(HistoryView);

        // Lượt mới nhất của 1 số giấy (v1.27: 9 hoặc 12 số, không theo loại giấy), để form gợi ý Vào/Ra và tự điền họ tên. Không ghi nhật ký: bảo vệ gọi mỗi lần quét.
        gate.MapGet("/passes/last", async (string? idNumber, GateStore store, CancellationToken ct) =>
        {
            if (GateRules.AnyIdNumber(idNumber) is not { } id) return ApiProblem.Validation("idNumber", GateRules.AnyIdNumberError);
            return await store.LastAsync(id, ct) is { } last ? Results.Ok(GateRules.Last(last)) : Results.NoContent();
        }).RequirePermission(Permissions.GateScan);

        gate.MapGet("/passes", async (string? idNumber, string? q, string? gender, string? direction, string? from, string? to, string? page, string? pageSize,
            HttpContext http, GateStore store, AuditLog audit, TimeProvider time) =>
        {
            var errors = new Dictionary<string, string[]>();
            string? id = null;
            if (!string.IsNullOrWhiteSpace(idNumber) && (id = GateRules.AnyIdNumber(idNumber)) is null)
                errors["idNumber"] = [GateRules.AnyIdNumberError];
            // q (v1.22): một phần số CCCD (chỉ chữ số) hoặc một phần họ tên, không phân biệt hoa thường và dấu.
            var term = string.IsNullOrWhiteSpace(q) ? null : System.Text.RegularExpressions.Regex.Replace(q.Trim(), @"\s+", " ");
            if (term is { Length: > 100 }) errors["q"] = ["Từ khoá dài tối đa 100 ký tự."];
            // v1.23: lọc giới tính, hướng (bỏ trống = tất cả).
            if (gender is not (null or "" or "Nam" or "Nữ")) errors["gender"] = ["Giới tính phải là 'Nam' hoặc 'Nữ'."];
            if (direction is not (null or "" or "in" or "out")) errors["direction"] = ["Hướng phải là 'in' hoặc 'out'."];
            var (start, end) = GateRules.Range(from, to, time, errors);
            var paging = PageRequest.Parse(page, pageSize, null, null, 50, Sorts, errors);
            if (errors.Count > 0) return ApiProblem.Validation(errors);

            var result = await store.PageAsync(id, term, string.IsNullOrEmpty(gender) ? null : gender, string.IsNullOrEmpty(direction) ? null : direction, start, end, paging, http.RequestAborted);
            // Tra lịch sử của 1 người là xem dữ liệu cá nhân (Nghị định 13/2023): để lại dấu vết, 1 dòng mỗi 10 phút như view.finance.
            if (id is not null || term is not null)
                await audit.WriteViewAsync(http, "view.gate_person", AuditLog.Actor(http),
                    $"{(id is not null ? $"số giấy {id}" : $"tìm \"{term}\"")}, từ {GateRules.Date(start)} đến {GateRules.Date(end)}.");
            return Results.Ok(result);
        }).RequirePermission(HistoryView);

        gate.MapGet("/stats", async (string? from, string? to, GateStore store, TimeProvider time, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            var (start, end) = GateRules.Range(from, to, time, errors);
            if (errors.Count > 0) return ApiProblem.Validation(errors);
            return Results.Ok(await store.StatsAsync(start, end, ct));
        }).RequirePermission(StatsView);

        return api;
    }

    /// <summary>Tạo/nâng cấp schema gate lúc khởi động, như PortDbContext và AuthDbContext.</summary>
    public static async Task InitializeGateAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        var factory = services.GetRequiredService<IDbContextFactory<GateDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.MigrateAsync(ct);
    }
}
