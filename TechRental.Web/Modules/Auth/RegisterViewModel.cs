using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Auth;

public sealed class RegisterViewModel
{
    [Required, StringLength(150)]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, RegularExpression(@"^\s*[^@\s]+@[gG][mM][aA][iI][lL]\.[cC][oO][mM]\s*$", ErrorMessage = "Vui lòng nhập địa chỉ Gmail kết thúc bằng @gmail.com.")]
    [Display(Name = "Gmail")]
    public string Email { get; set; } = string.Empty;

    [Required, Phone]
    [Display(Name = "Số điện thoại")]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8)]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password))]
    [DataType(DataType.Password)]
    [Display(Name = "Nhập lại mật khẩu")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
