using DvpDashboard.Api.Modules.Identity.Auth;
using DvpDashboard.Api.Modules.Identity.Contracts;
using DvpDashboard.Api.Modules.Identity.Public;
using DvpDashboard.Api.Modules.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Modules.Identity.Admin;

/// <summary>
/// Cài đặt bảo mật (contract v1.16 mục 18.1): thời hạn phiên, trượt hay không, số lần sai trước khi khoá, thời gian khoá.
/// Có hiệu lực ở lần cấp cookie / lần nhập sai / lần khoá kế tiếp (xem <see cref="SecuritySettingsStore"/>, AuthSetup).
/// </summary>
internal static class SettingsAdmin
{
    public static void Map(RouteGroupBuilder admin)
    {
        admin.MapGet("/settings", async (ISender sender, CancellationToken ct) => Results.Ok(await sender.Send(new GetSecuritySettingsQuery(), ct)))
            .RequirePermission(Permissions.AdminSettings);
        admin.MapPut("/settings", async (SecuritySettingsRequest? body, AdminActor actor, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdateSecuritySettingsCommand(body, actor), ct)).ToResult(value => Results.Ok(value)))
            .RequirePermission(Permissions.AdminSettings);
    }

    internal static SecuritySettingsDto ToDto(SecuritySettings s) =>
        new(s.SessionMinutes, s.SlidingSession, s.LockoutAttempts, s.LockoutMinutes, IsoTime.Utc(s.UpdatedAtUtc), s.UpdatedBy, s.ConcurrencyStamp);
}

public sealed record GetSecuritySettingsQuery : IQuery<SecuritySettingsDto>;

public sealed class GetSecuritySettingsHandler(SecuritySettingsStore store) : IQueryHandler<GetSecuritySettingsQuery, SecuritySettingsDto>
{
    public async ValueTask<SecuritySettingsDto> Handle(GetSecuritySettingsQuery query, CancellationToken cancellationToken) =>
        SettingsAdmin.ToDto(await store.GetAsync(cancellationToken));
}

/// <summary>Lưu cài đặt; concurrencyStamp bắt buộc (409 khi form đã cũ). Xoá cache ngay sau commit.</summary>
public sealed record UpdateSecuritySettingsCommand(SecuritySettingsRequest? Body, AdminActor Actor) : ICommand<Result<SecuritySettingsDto>>;

public sealed class UpdateSecuritySettingsHandler(AuthDbContext db, SecuritySettingsStore store, AuditLog audit, TimeProvider time)
    : ICommandHandler<UpdateSecuritySettingsCommand, Result<SecuritySettingsDto>>
{
    public async ValueTask<Result<SecuritySettingsDto>> Handle(UpdateSecuritySettingsCommand command, CancellationToken cancellationToken)
    {
        var body = command.Body;
        var errors = new Dictionary<string, string[]>();
        Range(body?.SessionMinutes, SecuritySettings.MinSessionMinutes, SecuritySettings.MaxSessionMinutes, "sessionMinutes", "Thời hạn phiên", "phút", errors);
        if (body?.SlidingSession is null) errors["slidingSession"] = ["Chọn có tự gia hạn phiên khi đang dùng hay không."];
        Range(body?.LockoutAttempts, SecuritySettings.MinLockoutAttempts, SecuritySettings.MaxLockoutAttempts, "lockoutAttempts", "Số lần nhập sai", "lần", errors);
        Range(body?.LockoutMinutes, SecuritySettings.MinLockoutMinutes, SecuritySettings.MaxLockoutMinutes, "lockoutMinutes", "Thời gian khoá", "phút", errors);
        if (string.IsNullOrWhiteSpace(body?.ConcurrencyStamp)) errors["concurrencyStamp"] = ["Thiếu concurrencyStamp. Tải lại cài đặt rồi thử lại."];
        if (errors.Count > 0) return ApiError.Validation(errors);

        SecuritySettings before;
        SecuritySettingsRecord row;
        // Khoá quản trị: hai người lưu cùng lúc (kể cả lần lưu đầu tiên, khi chưa có dòng) thì người sau thấy stamp đã đổi và nhận 409.
        await using (var tx = await AdminWriteLock.BeginAsync(db, cancellationToken))
        {
            var existing = await db.SecuritySettings.SingleOrDefaultAsync(s => s.Id == SecuritySettingsRecord.SingletonId, cancellationToken);
            before = existing is null ? SecuritySettings.Default : SecuritySettings.From(existing);
            if (body!.ConcurrencyStamp != before.ConcurrencyStamp)
                return ApiError.Conflict("concurrency_conflict", "Cài đặt vừa được người khác sửa. Tải lại rồi thử lại.");
            row = existing ?? db.SecuritySettings.Add(new SecuritySettingsRecord()).Entity;
            row.SessionMinutes = body.SessionMinutes!.Value;
            row.SlidingSession = body.SlidingSession!.Value;
            row.LockoutAttempts = body.LockoutAttempts!.Value;
            row.LockoutMinutes = body.LockoutMinutes!.Value;
            row.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
            row.UpdatedBy = command.Actor.UserName;
            row.ConcurrencyStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        store.Invalidate();

        var after = SecuritySettings.From(row);
        await audit.WriteAsync(command.Actor.Ip, "settings.update", command.Actor.UserName, Describe(before, after));
        return SettingsAdmin.ToDto(after);
    }

    private static void Range(int? value, int min, int max, string field, string label, string unit, Dictionary<string, string[]> errors)
    {
        if (value is null || value < min || value > max) errors[field] = [$"{label} phải là số nguyên từ {min} đến {max} {unit}."];
    }

    /// <summary>Giá trị cũ → mới của trường đổi (contract 18.1), ví dụ "Hết phiên: 60 → 30 phút; Khoá sau: 5 → 3 lần".</summary>
    private static string Describe(SecuritySettings before, SecuritySettings after)
    {
        var changes = new List<string>();
        if (before.SessionMinutes != after.SessionMinutes) changes.Add($"Hết phiên: {before.SessionMinutes} → {after.SessionMinutes} phút");
        if (before.SlidingSession != after.SlidingSession)
            changes.Add($"Tự gia hạn khi đang dùng: {(before.SlidingSession ? "có" : "không")} → {(after.SlidingSession ? "có" : "không")}");
        if (before.LockoutAttempts != after.LockoutAttempts) changes.Add($"Khoá sau: {before.LockoutAttempts} → {after.LockoutAttempts} lần");
        if (before.LockoutMinutes != after.LockoutMinutes) changes.Add($"Thời gian khoá: {before.LockoutMinutes} → {after.LockoutMinutes} phút");
        return changes.Count == 0 ? "Lưu cài đặt bảo mật, không đổi giá trị nào." : string.Join("; ", changes);
    }
}
