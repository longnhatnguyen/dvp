using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;


namespace DvpDashboard.Api.Modules.Identity.Auth;

/// <summary>
/// Luật mật khẩu (contract mục 5, v1.15): có ít nhất 1 chữ viết hoa và 1 ký tự đặc biệt. Độ dài (≥ 6) do IdentityOptions.Password lo.
/// Không dùng <c>RequireUppercase</c>/<c>RequireNonAlphanumeric</c> của Identity vì chúng chỉ hiểu ASCII: "Đ" không được tính là chữ hoa,
/// còn "ă" lại bị tính là ký tự đặc biệt.
/// </summary>
public sealed class PasswordPolicyValidator : IPasswordValidator<AppUser>
{
    public static bool HasUpper(string password) => password.Any(char.IsUpper);

    /// <summary>
    /// Ký tự đặc biệt: không phải chữ, số, khoảng trắng (vd @ # ! .). Dấu tổ hợp (gõ tiếng Việt kiểu NFD) và ký tự vô hình
    /// (định dạng, vd U+200B, U+FEFF) cũng không tính.
    /// </summary>
    public static bool HasSpecial(string password) => password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c) && !IsMarkOrFormat(c));

    private static bool IsMarkOrFormat(char c) => CharUnicodeInfo.GetUnicodeCategory(c) is
        UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format;

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        var errors = new List<IdentityError>();
        if (password is null || !HasUpper(password)) errors.Add(manager.ErrorDescriber.PasswordRequiresUpper());
        if (password is null || !HasSpecial(password)) errors.Add(manager.ErrorDescriber.PasswordRequiresNonAlphanumeric());
        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. errors]));
    }
}

/// <summary>Mật khẩu tạm (contract mục 5): 12 ký tự, có chữ hoa, chữ thường, chữ số và ký tự đặc biệt; bỏ các ký tự dễ nhầm 0 O 1 l I.</summary>
public static class PasswordGenerator
{
    private const string Specials = "@#$%&*!?";
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789" + Specials;

    public static string Generate(int length = 12)
    {
        while (true)
        {
            var password = new string(RandomNumberGenerator.GetItems<char>(Alphabet, length));
            if (password.Any(char.IsAsciiLetterUpper) && password.Any(char.IsAsciiLetterLower) && password.Any(char.IsAsciiDigit)
                && password.Any(c => Specials.Contains(c)))
                return password;
        }
    }
}

/// <summary>Thông báo lỗi tiếng Việt cho các lỗi Identity mà ứng dụng có thể gặp. Code giữ nguyên để code khác so khớp.</summary>
public sealed class VietnameseIdentityErrorDescriber : IdentityErrorDescriber
{
    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };

    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Đã có lỗi xảy ra.");
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Dữ liệu vừa được người khác sửa. Tải lại rồi thử lại.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Mật khẩu hiện tại không đúng.");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Mã xác thực không hợp lệ.");
    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName), "Tên đăng nhập chỉ gồm chữ thường không dấu, chữ số và các ký tự . _ -");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), $"Tên đăng nhập '{userName}' đã có người dùng.");
    public override IdentityError InvalidRoleName(string? role) => Error(nameof(InvalidRoleName), "Tên vai trò không hợp lệ.");
    public override IdentityError DuplicateRoleName(string role) => Error(nameof(DuplicateRoleName), $"Đã có vai trò tên '{role}'.");
    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "Tài khoản đã có mật khẩu.");
    public override IdentityError UserLockoutNotEnabled() => Error(nameof(UserLockoutNotEnabled), "Tài khoản không bật khoá tạm.");
    public override IdentityError UserAlreadyInRole(string role) => Error(nameof(UserAlreadyInRole), $"Tài khoản đã có vai trò '{role}'.");
    public override IdentityError UserNotInRole(string role) => Error(nameof(UserNotInRole), $"Tài khoản không có vai trò '{role}'.");
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Mật khẩu phải dài ít nhất {length} ký tự.");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Mật khẩu phải có ít nhất 1 chữ số.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Mật khẩu phải có ít nhất 1 chữ thường.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Mật khẩu phải có ít nhất 1 chữ viết hoa.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "Mật khẩu phải có ít nhất 1 ký tự đặc biệt (vd @ # ! .).");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Error(nameof(PasswordRequiresUniqueChars), $"Mật khẩu phải có ít nhất {uniqueChars} ký tự khác nhau.");
}
