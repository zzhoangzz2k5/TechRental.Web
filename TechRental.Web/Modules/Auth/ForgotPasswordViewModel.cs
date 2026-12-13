using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Auth;

public sealed class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email tài khoản."), EmailAddress(ErrorMessage = "Email không đúng định dạng."), Display(Name = "Email tài khoản")]
    public string Email { get; set; } = string.Empty;
}
