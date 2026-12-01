using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Operations;

public sealed class StaffCreateViewModel
{
    [Required, StringLength(150)] public string FullName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = string.Empty;
    [Required, MinLength(8), DataType(DataType.Password)] public string Password { get; set; } = string.Empty;
}
