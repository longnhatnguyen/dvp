using DvpDashboard.Api.Modules.Identity.Auth;

namespace DvpDashboard.Api.Modules.Identity.Public;

/// <summary>Tên policy giới hạn tần suất do Identity đăng ký (<see cref="AuthSetup"/>), cho endpoint của module khác.</summary>
public static class RateLimits
{
    /// <summary>Hạn mức chung cho API số liệu, tính theo người dùng.</summary>
    public const string Api = AuthSetup.ApiRateLimitPolicy;
}
