using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Auth;

public sealed class ProfileKycService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ProfileKycService(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IdentityResult> UpdateAsync(ApplicationUser user, ProfileViewModel model)
    {
        var normalizedIdentity = model.IdentityCardNumber.Trim();
        var identityUsed = await _db.Users.AnyAsync(candidate => candidate.Id != user.Id && candidate.IdentityCardNumber == normalizedIdentity);
        if (identityUsed)
        {
            return IdentityResult.Failed(new IdentityError { Code = "DuplicateIdentity", Description = "Số CCCD/CMND này đã được sử dụng." });
        }

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = model.PhoneNumber.Trim();
        user.IdentityCardNumber = normalizedIdentity;
        user.Address = model.Address?.Trim();
        return await _userManager.UpdateAsync(user);
    }

    public static bool IsComplete(ApplicationUser user) =>
        !string.IsNullOrWhiteSpace(user.PhoneNumber) && !string.IsNullOrWhiteSpace(user.IdentityCardNumber);
}
