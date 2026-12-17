using System.Text.Json.Nodes;

namespace DvpDashboard.Tests.Infrastructure;

public static class Json
{
    public static async Task<JsonObject> ReadObjectAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync())?.AsObject()
        ?? throw new Xunit.Sdk.XunitException("Body rỗng, mong đợi một object JSON.");

    public static async Task<JsonArray> ReadArrayAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync())?.AsArray()
        ?? throw new Xunit.Sdk.XunitException("Body rỗng, mong đợi một mảng JSON.");

    public static List<string> Strings(JsonNode? array) =>
        array?.AsArray().Select(n => (string?)n ?? "").ToList() ?? [];

    public static IEnumerable<JsonObject> Objects(JsonNode? array) =>
        array?.AsArray().Select(n => n!.AsObject()) ?? [];

    /// <summary>
    /// Mọi tên thuộc tính và giá trị chuỗi, đã giải mã. Không tìm trên JSON thô: serializer mặc định escape ký tự
    /// tiếng Việt thành \uXXXX, nên tìm "Cơ giới" trên chuỗi thô luôn "không thấy" dù dữ liệu có.
    /// </summary>
    public static IEnumerable<string> AllStrings(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (key, value) in obj)
                {
                    yield return key;
                    foreach (var s in AllStrings(value)) yield return s;
                }
                break;
            case JsonArray array:
                foreach (var item in array)
                    foreach (var s in AllStrings(item)) yield return s;
                break;
            case JsonValue value when value.TryGetValue<string>(out var text):
                yield return text;
                break;
        }
    }

    /// <summary>Mọi giá trị số ở bất cứ đâu trong cây JSON.</summary>
    public static IEnumerable<double> AllNumbers(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (_, value) in obj)
                    foreach (var n in AllNumbers(value)) yield return n;
                break;
            case JsonArray array:
                foreach (var item in array)
                    foreach (var n in AllNumbers(item)) yield return n;
                break;
            case JsonValue value when value.TryGetValue<double>(out var number):
                yield return number;
                break;
        }
    }

    public static JsonObject Kpi(JsonObject dashboard, string code) =>
        Objects(dashboard["kpis"]).SingleOrDefault(k => (string?)k["code"] == code)
        ?? throw new Xunit.Sdk.XunitException($"Không có KPI '{code}' trong tab {(string?)dashboard["tab"]}.");

    public static List<string> KpiCodes(JsonObject dashboard) => Objects(dashboard["kpis"]).Select(k => (string)k["code"]!).ToList();

    public static List<string> ReportIds(JsonObject dashboard) => Objects(dashboard["reports"]).Select(r => (string)r["id"]!).ToList();

    public static List<JsonObject> Alerts(JsonObject dashboard) => Objects(dashboard["alerts"]).ToList();
}
