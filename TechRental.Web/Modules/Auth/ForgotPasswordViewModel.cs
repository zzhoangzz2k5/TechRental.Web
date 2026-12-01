using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Auth;

public sealed class ForgotPasswordViewModel
{
    [Required, EmailAddress, Display(Name = "Email tài khoản")]
    public string Email { get; set; } = string.Empty;
}
