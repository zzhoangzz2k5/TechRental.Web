using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Auth;

public sealed class LoginViewModel
{
    [Required, EmailAddress]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Duy trì đăng nhập")]
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}
