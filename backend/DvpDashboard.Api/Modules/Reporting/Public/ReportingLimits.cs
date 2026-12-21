namespace DvpDashboard.Api.Modules.Reporting.Public;

/// <summary>Hằng số Reporting cho module khác dùng (const được chép thẳng vào IL, test kiến trúc không thấy nên phải đặt ở Public).</summary>
public static class ReportingLimits
{
    /// <summary>Độ dài tối đa của kỳ tuỳ chọn, tính cả hai đầu.</summary>
    public const int MaxCustomDays = 366;

    /// <summary>Nguồn số liệu ghi trong báo cáo.</summary>
    public const string SourceTos = "tos";
}
