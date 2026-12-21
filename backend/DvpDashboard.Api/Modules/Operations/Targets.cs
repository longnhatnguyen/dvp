using System.Globalization;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Public;
using DvpDashboard.Api.Modules.Operations.Contracts;
using DvpDashboard.Api.Modules.Operations.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Operations;

/// <summary>Kế hoạch và định mức nhập tay (contract v1.19 mục 20.5). Mọi endpoint cần <see cref="Permissions.DataTargets"/>; PUT qua XSRF middleware.</summary>
public static class TargetsEndpoints
{
    public static RouteGroupBuilder MapTargetsEndpoints(this RouteGroupBuilder api)
    {
        var targets = api.MapGroup("/targets").RequirePermission(Permissions.DataTargets);
        targets.MapGet("", async (string? year, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetTargetsQuery(year), ct)).ToResult(dto => Results.Ok(dto)));
        targets.MapPut("", async (TargetsRequest? body, AdminActor actor, ISender sender) =>
            (await sender.Send(new UpdateTargetsCommand(body, actor))).ToResult(dto => Results.Ok(dto)));
        return targets;
    }
}

public static class TargetsRules
{
    public const int MinYear = 2020;
    public const int MaxYear = 2100;
    public const decimal MaxValue = 10_000_000m;

    /// <summary>Lỗi của 1 số, null khi hợp lệ. Null (xoá ô) luôn hợp lệ.</summary>
    public static string? ValueError(decimal? value) => value switch
    {
        null => null,
        < 0 => "Số phải từ 0 trở lên.",
        > MaxValue => "Số tối đa 10.000.000.",
        { } v when decimal.Round(v, 2) != v => "Tối đa 2 chữ số thập phân.",
        _ => null,
    };

    public static async Task<TargetsDto> DtoAsync(PortDbContext db, int year, CancellationToken ct)
    {
        var rows = await db.OpsTargets.AsNoTracking().Where(t => t.Year == year || (t.Year == 0 && t.Month == 0)).ToListAsync(ct);
        var plans = OpsTargetKeys.Plans.ToDictionary(k => k, k => (IReadOnlyList<decimal?>)Enumerable.Range(1, 12)
            .Select(m => rows.FirstOrDefault(r => r.Key == k && r.Year == year && r.Month == m)?.Value).ToList());
        var norms = OpsTargetKeys.Norms.ToDictionary(k => k, k => rows.FirstOrDefault(r => r.Key == k && r.Year == 0)?.Value);
        var last = rows.MaxBy(r => r.UpdatedAt);
        return new TargetsDto(year, plans, norms, IsoTime.Utc(last?.UpdatedAt), last?.UpdatedBy);
    }

    public static string Text(decimal? value) => value is { } v ? v.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) : "trống";
}

/// <summary><c>GET /api/targets?year=</c>. Không gửi năm: năm hiện tại (giờ Việt Nam).</summary>
public sealed record GetTargetsQuery(string? Year) : IQuery<Result<TargetsDto>>;

public sealed class GetTargetsHandler(IDbContextFactory<PortDbContext> factory, TimeProvider time) : IQueryHandler<GetTargetsQuery, Result<TargetsDto>>
{
    public async ValueTask<Result<TargetsDto>> Handle(GetTargetsQuery query, CancellationToken cancellationToken)
    {
        var year = TosRules.TodayInVietnam(time).Year;
        if (!string.IsNullOrWhiteSpace(query.Year)
            && (!int.TryParse(query.Year.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out year)
                || year < TargetsRules.MinYear || year > TargetsRules.MaxYear))
            return ApiError.Validation("year", $"Năm phải từ {TargetsRules.MinYear} tới {TargetsRules.MaxYear}.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await TargetsRules.DtoAsync(db, year, cancellationToken);
    }
}

/// <summary>
/// Lưu kế hoạch của 1 năm và định mức chung. Khoá không gửi thì giữ nguyên; null là xoá ô. Ghi nhật ký <c>targets.update</c> với các ô đổi
/// (cũ → mới); không ô nào đổi vẫn ghi 1 dòng "Không đổi" như lịch đồng bộ (lưu là một thao tác quản trị).
/// </summary>
public sealed record UpdateTargetsCommand(TargetsRequest? Body, AdminActor Actor) : ICommand<Result<TargetsDto>>;

public sealed class UpdateTargetsHandler(IDbContextFactory<PortDbContext> factory, AuditLog audit, TimeProvider time, LiveService live)
    : ICommandHandler<UpdateTargetsCommand, Result<TargetsDto>>
{
    private const string LockResource = "port.OpsTargets";

    public async ValueTask<Result<TargetsDto>> Handle(UpdateTargetsCommand command, CancellationToken cancellationToken)
    {
        var body = command.Body;
        var errors = new Dictionary<string, string[]>();
        if (body?.Year is not { } year || year < TargetsRules.MinYear || year > TargetsRules.MaxYear)
        {
            errors["year"] = [$"Năm phải từ {TargetsRules.MinYear} tới {TargetsRules.MaxYear}."];
            year = 0;
        }
        foreach (var (key, values) in body?.Plans ?? [])
        {
            if (!OpsTargetKeys.Plans.Contains(key)) errors[key] = ["Không có kế hoạch này."];
            else if (values is null || values.Count != 12) errors[key] = ["Phải gửi đủ 12 tháng (null là trống)."];
            else if (values.Select(TargetsRules.ValueError).FirstOrDefault(e => e is not null) is { } error) errors[key] = [error];
        }
        foreach (var (key, value) in body?.Norms ?? [])
        {
            if (!OpsTargetKeys.Norms.Contains(key)) errors[key] = ["Không có định mức này."];
            else if (TargetsRules.ValueError(value) is { } error) errors[key] = [error];
        }
        if (errors.Count > 0) return ApiError.Validation(errors);

        // Ô muốn có sau khi lưu: (khoá, năm, tháng) → số hoặc null (xoá).
        var wanted = new Dictionary<(string Key, int Year, int Month), decimal?>();
        foreach (var (key, values) in body!.Plans ?? [])
            for (var m = 1; m <= 12; m++) wanted[(key, year, m)] = values![m - 1];
        foreach (var (key, value) in body.Norms ?? [])
            wanted[(key, 0, 0)] = value;

        var now = time.GetUtcNow().UtcDateTime;
        var changes = new List<string>();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using (var tx = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            // 2 lần lưu cùng lúc chạy nối tiếp: nhật ký "cũ → mới" của lần sau đọc đúng số lần trước đã ghi.
            await db.Database.ExecuteSqlRawAsync($"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = N'{LockResource}', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 51000, 'Không lấy được khoá kế hoạch (sp_getapplock).', 1;
                """, cancellationToken);
            var existing = await db.OpsTargets.AsTracking()
                .Where(t => t.Year == year || (t.Year == 0 && t.Month == 0)).ToListAsync(cancellationToken);
            foreach (var ((key, y, m), value) in wanted.OrderBy(w => w.Key.Key).ThenBy(w => w.Key.Month))
            {
                var row = existing.FirstOrDefault(r => r.Key == key && r.Year == y && r.Month == m);
                if (row?.Value == value) continue;
                var cell = y == 0 ? OpsTargetKeys.Label(key) : $"{OpsTargetKeys.Label(key)} T{m}/{y}";
                changes.Add($"{cell}: {TargetsRules.Text(row?.Value)} → {TargetsRules.Text(value)}");
                if (value is not { } v) db.OpsTargets.Remove(row!);
                else if (row is null)
                    db.OpsTargets.Add(new OpsTarget { Key = key, Year = y, Month = m, Value = v, UpdatedBy = command.Actor.UserName, UpdatedAt = now });
                else
                {
                    row.Value = v;
                    row.UpdatedBy = command.Actor.UserName;
                    row.UpdatedAt = now;
                }
            }
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        // Số ở màn Điều hành đổi ngay (mục 20.5): bỏ bản tính chung của chế độ Hiện tại.
        live.TargetsChanged();

        await audit.WriteAsync(command.Actor.Ip, "targets.update", command.Actor.UserName,
            $"Năm {year}: " + (changes.Count == 0 ? "Không đổi" : string.Join("; ", changes)));
        return await TargetsRules.DtoAsync(db, year, cancellationToken);
    }
}
