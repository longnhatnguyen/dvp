namespace DvpDashboard.Api.Modules.Gate.Contracts;

/// <summary>
/// Body <c>POST /api/gate/passes</c> (contract v1.21 mục 22.4). Mọi trường là chuỗi để tự kiểm và trả lỗi đúng tên trường,
/// thay vì để binder trả 400 chung khi ngày sai dạng.
/// v1.27: <c>DocType</c> tuỳ chọn, không gửi = <c>CCCD</c>; đặt cuối để không đổi thứ tự tham số cũ.
/// </summary>
public sealed record PassRequest(string? IdNumber, string? FullName, string? DateOfBirth, string? Gender, string? Direction, string? Note, string? DocType = null);

/// <summary>Body <c>PUT /api/gate/passes/{id}</c> (v1.24): các trường như POST cộng lý do sửa bắt buộc.</summary>
public sealed record PassEditRequest(
    string? IdNumber, string? FullName, string? DateOfBirth, string? Gender, string? Direction, string? Note, string? EditReason, string? DocType = null);

public sealed record PassDto(
    long Id, string IdNumber, string FullName, string? DateOfBirth, string? Gender, string Direction, string? Note, string At, string RecordedBy,
    string? EditReason, string? EditedBy, string? EditedAt, string DocType);

/// <summary>Lượt cuối cho form bảo vệ (contract 22): chỉ đủ để gợi ý Vào/Ra và tự điền; không có ghi chú, người ghi (dữ liệu tối thiểu).</summary>
/// <summary>v1.25: một lần sửa lượt, cho <c>GET /passes/{id}/edits</c>.</summary>
public sealed record PassEditDto(string Reason, string EditedBy, string EditedAt, IReadOnlyList<string> Changes);

public sealed record LastPassDto(string Direction, string At, string FullName, string? DateOfBirth, string? Gender, string DocType);

public sealed record GateDayDto(string Date, int In, int Out);

public sealed record GateStatsDto(
    string From, string To, int TotalIn, int TotalOut, int People, int InsideNow, double? AvgStayMinutes, IReadOnlyList<GateDayDto> ByDay);
