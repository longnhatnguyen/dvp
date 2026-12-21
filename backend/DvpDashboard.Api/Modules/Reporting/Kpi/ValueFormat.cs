using System.Globalization;

using DvpDashboard.Api.Modules.Reporting.Public;

namespace DvpDashboard.Api.Modules.Reporting.Kpi;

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

    // Cùng quy tắc với formatParts ở FE (contract mục 11). Từ 1 triệu trở lên đổi sang "triệu"/"tỷ", giữ tối đa
    // 4 chữ số có nghĩa. Nhờ vậy 1.041.499 và 1.046.261 đ/TEU hiện thành "1,04 triệu" và "1,05 triệu",
    // không cùng ra "1,0 triệu".
    private static string Currency(double value) => Math.Abs(value) switch
    {
        // Mốc 999,95 triệu chứ không phải 1 tỷ: số sát 1 tỷ làm tròn lên sẽ thành "1.000,0 triệu".
        >= 999_950_000 => Scaled(value / 1e9) + " tỷ",
        >= 1e6 => Scaled(value / 1e6) + " triệu",
        _ => value.ToString("N0", Vi) + " đ",
    };

    // 2 chữ số thập phân khi phần nguyên dưới 10, còn lại 1. Mốc 9,995 để số như 9,996 hiện "10,0" chứ không "10,00".
    private static string Scaled(double v) => v.ToString(Math.Abs(v) < 9.995 ? "N2" : "N1", Vi);
}
