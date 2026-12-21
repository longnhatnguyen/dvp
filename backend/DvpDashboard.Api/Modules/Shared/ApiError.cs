using Mediator;

namespace DvpDashboard.Api.Modules.Shared;

/// <summary>
/// Lỗi dự đoán trước được của 1 command/query (không tìm thấy, không đủ quyền, xung đột, dữ liệu sai).
/// Handler trả lỗi này thay vì ném, và không phụ thuộc HTTP; endpoint đổi sang ProblemDetails bằng <see cref="ToResult"/>,
/// ra đúng body của <see cref="ApiProblem"/> (contract mục 1).
/// </summary>
public sealed record ApiError(int Status, string Code, string Title, IDictionary<string, string[]>? Errors = null)
{
    public static ApiError Validation(IDictionary<string, string[]> errors, string title = "Dữ liệu chưa hợp lệ.") =>
        new(StatusCodes.Status400BadRequest, "validation", title, errors);

    public static ApiError Validation(string field, string message) =>
        Validation(new Dictionary<string, string[]> { [field] = [message] }, message);

    public static ApiError NotFound(string title) => new(StatusCodes.Status404NotFound, "not_found", title);

    public static ApiError Forbidden(string title) => new(StatusCodes.Status403Forbidden, "forbidden", title);

    public static ApiError Conflict(string code, string title) => new(StatusCodes.Status409Conflict, code, title);

    /// <summary>Lỗi validate (có <see cref="Errors"/>) ra ValidationProblem; còn lại ra ProblemDetails có <c>code</c>.</summary>
    public IResult ToResult() => Errors is not null ? ApiProblem.Validation(Errors, Title) : ApiProblem.Of(Status, Code, Title);
}

/// <summary>Kết quả của 1 command/query: giá trị, hoặc 1 lỗi dự đoán trước được. Lệnh không trả gì dùng <see cref="Unit"/>.</summary>
public readonly record struct Result<T>(T? Value, ApiError? Error)
{
    public static implicit operator Result<T>(T value) => new(value, null);
    public static implicit operator Result<T>(ApiError error) => new(default, error);

    /// <summary>Lỗi thì ra ProblemDetails, thành công thì ra <paramref name="ok"/>.</summary>
    public IResult ToResult(Func<T, IResult> ok) => Error is { } error ? error.ToResult() : ok(Value!);
}
