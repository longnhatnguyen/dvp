using System.Globalization;

namespace DvpDashboard.Api.Modules.Shared;

public static class IsoTime
{
    /// <summary>Giờ UTC lưu trong DB (EF trả về Kind = Unspecified) → "2026-12-16T13:05:00Z".</summary>
    public static string Utc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    public static string? Utc(DateTime? value) => value is { } v ? Utc(v) : null;
}
