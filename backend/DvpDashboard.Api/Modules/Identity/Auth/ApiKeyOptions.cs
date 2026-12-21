using System.Globalization;
using System.Net;
using Microsoft.Extensions.Options;


namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>Một phần tử của mảng cấu hình <c>ApiKeys</c> (contract v1.18 mục 19). Chỉ lưu SHA-256 của khoá, không bao giờ khoá gốc.</summary>
public sealed class ApiKeyEntry
{
    public string? Name { get; set; }
    public string? KeyHash { get; set; }
    public string? UserName { get; set; }
    public List<string>? AllowedIps { get; set; }
    public string? ExpiresAt { get; set; }
}

/// <summary>Mảng <c>ApiKeys</c> ở gốc cấu hình (User Secrets hoặc biến môi trường, không bao giờ trong repo).</summary>
public sealed class ApiKeyOptions
{
    public const string Section = "ApiKeys";

    public List<ApiKeyEntry> Keys { get; set; } = [];
}

/// <summary>Khoá đã kiểm và chuyển dạng: hash 32 byte, IP đã quy IPv4-mapped về IPv4.</summary>
public sealed record ApiKey(string Name, byte[] Hash, string UserName, IReadOnlyList<IPAddress> AllowedIps, DateOnly? ExpiresAt);

/// <summary>
/// Kiểm cấu hình lúc khởi động (ValidateOnStart): sai thì máy chủ không chạy. Thông báo chỉ nêu vị trí phần tử và tên trường,
/// không bao giờ in giá trị hash (lộ hash cho phép dò khoá offline với khoá yếu).
/// </summary>
public sealed class ApiKeyOptionsValidator : IValidateOptions<ApiKeyOptions>
{
    public ValidateOptionsResult Validate(string? name, ApiKeyOptions options)
    {
        ApiKeyConfig.Parse(options.Keys, out var errors);
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}

public static class ApiKeyConfig
{
    public static IReadOnlyList<ApiKey> Parse(IReadOnlyList<ApiKeyEntry> entries, out List<string> errors)
    {
        errors = [];
        var keys = new List<ApiKey>();
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var hashes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var at = $"{ApiKeyOptions.Section}:{i}";
            var before = errors.Count;
            var keyName = e.Name?.Trim() ?? "";
            var hash = e.KeyHash?.Trim() ?? "";
            var userName = e.UserName?.Trim() ?? "";

            if (keyName.Length == 0) errors.Add($"{at}: thiếu Name.");
            else if (names.TryGetValue(keyName, out var sameName)) errors.Add($"{at}: Name trùng với {ApiKeyOptions.Section}:{sameName}.");
            else names[keyName] = i;

            if (hash.Length == 0) errors.Add($"{at}: thiếu KeyHash.");
            else if (hash.Length != 64 || !hash.All(char.IsAsciiHexDigit)) errors.Add($"{at}: KeyHash phải là SHA-256 dạng 64 ký tự hex.");
            else if (hashes.TryGetValue(hash, out var sameHash)) errors.Add($"{at}: KeyHash trùng với {ApiKeyOptions.Section}:{sameHash}.");
            else hashes[hash] = i;

            if (userName.Length == 0) errors.Add($"{at}: thiếu UserName.");

            var ips = new List<IPAddress>();
            foreach (var raw in e.AllowedIps ?? [])
            {
                if (IPAddress.TryParse(raw?.Trim(), out var ip)) ips.Add(Normalize(ip));
                else errors.Add($"{at}: AllowedIps có giá trị không phải địa chỉ IP.");
            }

            DateOnly? expiresAt = null;
            if (!string.IsNullOrWhiteSpace(e.ExpiresAt))
            {
                if (DateOnly.TryParseExact(e.ExpiresAt.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    expiresAt = date;
                else errors.Add($"{at}: ExpiresAt phải có dạng yyyy-MM-dd.");
            }

            if (errors.Count == before) keys.Add(new ApiKey(keyName, Convert.FromHexString(hash), userName, ips, expiresAt));
        }
        return keys;
    }

    /// <summary>IPv4-mapped (::ffff:a.b.c.d) quy về IPv4, như khoá hạn mức theo máy (<see cref="AuthSetup.ClientKey"/>).</summary>
    public static IPAddress Normalize(IPAddress ip) => ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
}

/// <summary>Khoá đã kiểm, dựng 1 lần. Đọc <c>Value</c> chạy validator: cấu hình sai thì ném lỗi ở đây (và đã ném sớm hơn lúc khởi động).</summary>
public sealed class ApiKeyStore(IOptions<ApiKeyOptions> options)
{
    public IReadOnlyList<ApiKey> Keys { get; } = ApiKeyConfig.Parse(options.Value.Keys, out _);
}
