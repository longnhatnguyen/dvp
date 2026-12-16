using System.Globalization;

namespace DvpDashboard.Api.Kpi;

/// <summary>Định dạng số kiểu Việt Nam cho văn bản cảnh báo (FE tự định dạng phần hiển thị chính).</summary>
public static class ValueFormat
{
    // Tự dựng thay vì GetCultureInfo("vi-VN"). Ảnh container không có ICU (Alpine, chiseled) chạy ở
    // invariant globalization, khi đó tra culture theo tên sẽ ném exception.
    private static readonly NumberFormatInfo Vi = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public static string Format(KpiDefinition def, double value) => def.Format switch
    {
        KpiRegistry.Currency => Currency(value),
        KpiRegistry.Percent => value.ToString("N1", Vi) + "%",
        _ => value.ToString("N" + def.Decimals, Vi) + " " + def.Unit,
    };

    public static string Number(double value, int decimals) => value.ToString("N" + decimals, Vi);

    public static string SignedPercent(double value) => (value >= 0 ? "+" : "−") + Math.Abs(value).ToString("N1", Vi) + "%";

    private static string Currency(double value) => Math.Abs(value) switch
    {
        >= 1e9 => (value / 1e9).ToString("N1", Vi) + " tỷ",
        >= 1e6 => (value / 1e6).ToString("N1", Vi) + " triệu",
        _ => value.ToString("N0", Vi) + " đ",
    };
}
