using Microsoft.AspNetCore.Identity;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Auth;

public sealed class RegisterService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public RegisterService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<IdentityResult> RegisterCustomerAsync(RegisterViewModel model)
    {
        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            PhoneNumber = model.PhoneNumber.Trim(),
            FullName = model.FullName.Trim()
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            return result;
        }

        var roleResult = await _userManager.AddToRoleAsync(user, "Customer");
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            return roleResult;
        }

        return IdentityResult.Success;
    }
}
