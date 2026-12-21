using DvpDashboard.Api.Modules.Identity.Auth;

namespace DvpDashboard.Tests;

/// <summary>Luật mật khẩu (contract mục 5) ở mức hàm: chữ hoa có dấu và ký tự đặc biệt theo Unicode.</summary>
public class PasswordPolicyTests
{
    [Theory]
    [InlineData("đĐăng@x", true)]   // chữ hoa có dấu, không có chữ hoa ASCII
    [InlineData("abcÂ!", true)]
    [InlineData("abc@12", false)]
    public void HasUpper_counts_accented_capitals(string password, bool expected) =>
        Assert.Equal(expected, PasswordPolicyValidator.HasUpper(password));

    [Theory]
    [InlineData("Abc@x", true)]
    [InlineData("Abc.x", true)]
    [InlineData("Abcdef12", false)]          // chữ số
    [InlineData("ABCDEFăê", false)]          // chữ có dấu (NFC)
    [InlineData("Matkhấu", false)] // dấu tổ hợp (NFD)
    [InlineData("Abc def", false)]           // khoảng trắng
    [InlineData("Abc​﻿", false)]   // ký tự vô hình
    public void HasSpecial_excludes_letters_digits_spaces_marks_and_invisible(string password, bool expected) =>
        Assert.Equal(expected, PasswordPolicyValidator.HasSpecial(password));
}
