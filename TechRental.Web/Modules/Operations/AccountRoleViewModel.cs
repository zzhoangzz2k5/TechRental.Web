namespace TechRental.Web.Modules.Operations;

public sealed class AccountRoleViewModel
{
    public string UserId { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;
    public bool IsLockedOut { get; init; }
}
