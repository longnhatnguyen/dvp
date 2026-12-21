using Microsoft.AspNetCore.Http.HttpResults;

namespace DvpDashboard.Api.Modules.Shared;

/// <summary>
/// Lỗi theo contract mục 1: ProblemDetails gồm <c>status</c>, <c>title</c> tiếng Việt hiển thị thẳng được,
/// và <c>code</c> cho máy đọc. Lỗi validate có thêm <c>errors</c>.
/// </summary>
public static class ApiProblem
{
    public const string CodeKey = "code";

    /// <summary>Mã và tiêu đề mặc định cho lỗi do framework sinh ra (route lạ, sai kiểu tham số, body không phải JSON...).</summary>
    private static readonly Dictionary<int, (string Code, string Title)> Defaults = new()
    {
        [StatusCodes.Status400BadRequest] = ("validation", "Yêu cầu không hợp lệ."),
        [StatusCodes.Status401Unauthorized] = ("unauthenticated", "Bạn chưa đăng nhập hoặc phiên làm việc đã hết hạn."),
        [StatusCodes.Status403Forbidden] = ("forbidden", "Bạn không có quyền thực hiện thao tác này."),
        [StatusCodes.Status404NotFound] = ("not_found", "Không tìm thấy."),
        [StatusCodes.Status405MethodNotAllowed] = ("method_not_allowed", "Phương thức này không được hỗ trợ."),
        [StatusCodes.Status415UnsupportedMediaType] = ("unsupported_media_type", "Chỉ nhận dữ liệu dạng JSON."),
        [StatusCodes.Status429TooManyRequests] = ("rate_limited", "Bạn thao tác quá nhiều lần. Vui lòng thử lại sau."),
    };

    public static ProblemHttpResult Of(int status, string code, string title, IDictionary<string, object?>? extensions = null)
    {
        var ext = new Dictionary<string, object?>(extensions ?? new Dictionary<string, object?>()) { [CodeKey] = code };
        return TypedResults.Problem(title: title, statusCode: status, extensions: ext);
    }

    public static ValidationProblem Validation(IDictionary<string, string[]> errors, string title = "Dữ liệu chưa hợp lệ.") =>
        TypedResults.ValidationProblem(errors, title: title, extensions: new Dictionary<string, object?> { [CodeKey] = "validation" });

    public static ValidationProblem Validation(string field, string message) =>
        Validation(new Dictionary<string, string[]> { [field] = [message] }, message);

    public static ProblemHttpResult NotFound(string title = "Không tìm thấy.") => Of(StatusCodes.Status404NotFound, "not_found", title);

    public static ProblemHttpResult Forbidden(string title = "Bạn không có quyền thực hiện thao tác này.") =>
        Of(StatusCodes.Status403Forbidden, "forbidden", title);

    public static ProblemHttpResult Conflict(string code, string title) => Of(StatusCodes.Status409Conflict, code, title);

    /// <summary>Ghi lỗi thẳng vào response, cho middleware và sự kiện cookie (nơi không trả về IResult).</summary>
    public static Task WriteAsync(HttpContext http, int status, string code, string title, IDictionary<string, object?>? extensions = null) =>
        Of(status, code, title, extensions).ExecuteAsync(http);

    /// <summary>
    /// Điền <c>code</c> và <c>title</c> tiếng Việt cho ProblemDetails chưa có mã, tức lỗi do framework sinh ra.
    /// Lỗi do ứng dụng trả về đã có mã nên giữ nguyên.
    /// </summary>
    public static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        if (problem.Extensions.ContainsKey(CodeKey)) return;

        var status = problem.Status ?? context.HttpContext.Response.StatusCode;
        var (code, title) = Defaults.TryGetValue(status, out var known) ? known
            : status >= 500 ? ("internal_error", "Hệ thống gặp lỗi. Vui lòng thử lại sau.")
            : ("error", "Yêu cầu không thực hiện được.");
        problem.Extensions[CodeKey] = code;
        problem.Title = title;
        if (code == "validation" && problem is not HttpValidationProblemDetails && !problem.Extensions.ContainsKey("errors"))
            problem.Extensions["errors"] = new Dictionary<string, string[]>();
    }
}
