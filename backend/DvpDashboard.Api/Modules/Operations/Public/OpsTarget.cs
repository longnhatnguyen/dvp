
namespace DvpDashboard.Api.Modules.Operations.Public;

/// <summary>
/// Kế hoạch và định mức nhập tay (contract v1.19 mục 20.5): 1 dòng = 1 ô. Kế hoạch theo tháng (<see cref="Year"/>, <see cref="Month"/> 1–12);
/// định mức và sức chứa dùng chung mọi kỳ (<see cref="Year"/> = <see cref="Month"/> = 0). Ô trống (null trên API) là không có dòng.
/// </summary>
public sealed class OpsTarget
{
    public string Key { get; set; } = "";
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Value { get; set; }
    public string UpdatedBy { get; set; } = "";
    /// <summary>UTC.</summary>
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Khoá của <see cref="OpsTarget"/>. Đổi danh sách này phải đổi contract mục 20.5 và màn nhập ở FE cùng lúc.</summary>
public static class OpsTargetKeys
{
    public const string ContainerTeuPlan = "container_teu_plan";
    public const string RoroUnitsPlan = "roro_units_plan";
    public const string ContainerBph = "container_bph";
    public const string GateMinutes = "gate_minutes";
    public const string RoroUph = "roro_uph";
    public const string RoroYardCapacity = "roro_yard_capacity";

    /// <summary>Kế hoạch theo tháng, thứ tự hiển thị.</summary>
    public static readonly IReadOnlyList<string> Plans = [ContainerTeuPlan, RoroUnitsPlan];

    /// <summary>Định mức, chuẩn, sức chứa: một số chung (Year = Month = 0), thứ tự hiển thị.</summary>
    public static readonly IReadOnlyList<string> Norms = [ContainerBph, GateMinutes, RoroUph, RoroYardCapacity];

    /// <summary>Nhãn tiếng Việt cho nhật ký <c>targets.update</c>.</summary>
    public static string Label(string key) => key switch
    {
        ContainerTeuPlan => "Kế hoạch container (TEU)",
        RoroUnitsPlan => "Kế hoạch ô tô (xe)",
        ContainerBph => "Định mức năng suất container (moves/h)",
        GateMinutes => "Chuẩn thời gian xe qua cảng (phút)",
        RoroUph => "Định mức năng suất ô tô (xe/h)",
        RoroYardCapacity => "Sức chứa bãi ô tô (xe)",
        _ => key,
    };
}
