using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Auth;

public sealed class ProfileViewModel
{
    [Required, StringLength(150)]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = string.Empty;

    [Required, Phone]
    [Display(Name = "Số điện thoại")]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required, RegularExpression(@"^\d{9,12}$", ErrorMessage = "CCCD/CMND gồm 9 đến 12 chữ số.")]
    [Display(Name = "Số CCCD/CMND")]
    public string IdentityCardNumber { get; set; } = string.Empty;

    [StringLength(300)]
    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }
}
