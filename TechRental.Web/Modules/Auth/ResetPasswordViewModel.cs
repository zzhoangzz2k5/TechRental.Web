using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Auth;

public sealed class ResetPasswordViewModel
{
    [Required(ErrorMessage = "Thiếu địa chỉ email."), EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Thiếu mã xác thực đặt lại mật khẩu.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới."), MinLength(8, ErrorMessage = "Mật khẩu mới phải có ít nhất 8 ký tự."), DataType(DataType.Password), Display(Name = "Mật khẩu mới")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới."), DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp."), Display(Name = "Nhập lại mật khẩu")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
