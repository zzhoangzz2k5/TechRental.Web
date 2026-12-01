using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Operations;

[Authorize(Roles = "Admin"), Route("quan-tri/nhan-vien")]
public sealed class StaffAdminController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly RoleManager<IdentityRole> _roles;
    public StaffAdminController(UserManager<ApplicationUser> users, RoleManager<IdentityRole> roles)
    {
        _users = users;
        _roles = roles;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        return View(await LoadAccountsAsync());
    }

    [HttpPost("tao"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StaffCreateViewModel input)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Input"] = input;
            ViewData["Errors"] = ModelState.Values.SelectMany(value => value.Errors).Select(error => error.ErrorMessage).ToArray();
            return View("Index", await LoadAccountsAsync());
        }
        var email = input.Email.Trim();
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = input.FullName.Trim() };
        var result = await _users.CreateAsync(user, input.Password);
        if (result.Succeeded)
        {
            var roleResult = await _users.AddToRoleAsync(user, "Staff");
            if (roleResult.Succeeded)
            {
                TempData["Success"] = $"Đã tạo tài khoản nhân viên {email}.";
                return RedirectToAction(nameof(Index));
            }
            await _users.DeleteAsync(user);
            result = roleResult;
        }
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
        ViewData["Input"] = input;
        ViewData["Errors"] = ModelState.Values.SelectMany(value => value.Errors).Select(error => error.ErrorMessage).ToArray();
        return View("Index", await LoadAccountsAsync());
    }

    [HttpPost("phan-quyen"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignRole(string userId, string roleName, CancellationToken cancellationToken)
    {
        var allowedRoles = new[] { "Admin", "Staff", "Customer" };
        if (!allowedRoles.Contains(roleName, StringComparer.Ordinal))
        {
            TempData["Error"] = "Vai trò không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            TempData["Error"] = "Không tìm thấy tài khoản.";
            return RedirectToAction(nameof(Index));
        }
        var user = await _users.FindByIdAsync(userId);
        if (user is null || !await _roles.RoleExistsAsync(roleName))
        {
            TempData["Error"] = "Không tìm thấy tài khoản hoặc vai trò.";
            return RedirectToAction(nameof(Index));
        }

        var currentRoles = await _users.GetRolesAsync(user);
        var isCurrentUser = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value == user.Id;
        if (isCurrentUser && roleName != "Admin")
        {
            TempData["Error"] = "Bạn không thể tự hạ quyền tài khoản đang đăng nhập.";
            return RedirectToAction(nameof(Index));
        }
        if (currentRoles.Contains("Admin", StringComparer.Ordinal) && roleName != "Admin")
        {
            var admins = await _users.GetUsersInRoleAsync("Admin");
            var otherActiveAdmins = admins.Count(admin => admin.Id != user.Id
                && (admin.LockoutEnd is null || admin.LockoutEnd <= DateTimeOffset.UtcNow));
            if (otherActiveAdmins == 0)
            {
                TempData["Error"] = "Không thể hạ quyền Admin cuối cùng còn hoạt động. Hãy cấp quyền Admin cho tài khoản khác trước.";
                return RedirectToAction(nameof(Index));
            }
        }

        if (currentRoles.Count == 1 && currentRoles[0] == roleName)
        {
            TempData["Success"] = "Tài khoản đã có vai trò này.";
            return RedirectToAction(nameof(Index));
        }

        var removeResult = await _users.RemoveFromRolesAsync(user, currentRoles);
        if (!removeResult.Succeeded)
        {
            TempData["Error"] = string.Join("; ", removeResult.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Index));
        }

        var addResult = await _users.AddToRoleAsync(user, roleName);
        if (!addResult.Succeeded)
        {
            if (currentRoles.Count > 0) await _users.AddToRolesAsync(user, currentRoles);
            TempData["Error"] = string.Join("; ", addResult.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Index));
        }

        await _users.UpdateSecurityStampAsync(user);
        TempData["Success"] = $"Đã gán quyền {roleName} cho {user.Email}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("tai-khoan/{userId}/khoa"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(string userId)
    {
        var user = await _users.FindByIdAsync(userId);
        if (user is null)
        {
            TempData["Error"] = "Không tìm thấy tài khoản.";
            return RedirectToAction(nameof(Index));
        }

        var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (currentUserId == user.Id)
        {
            TempData["Error"] = "Bạn không thể tự khóa tài khoản đang đăng nhập.";
            return RedirectToAction(nameof(Index));
        }

        var locked = user.LockoutEnd > DateTimeOffset.UtcNow;
        if (!locked && await _users.IsInRoleAsync(user, "Admin"))
        {
            var admins = await _users.GetUsersInRoleAsync("Admin");
            var otherActiveAdmins = admins.Count(admin => admin.Id != user.Id
                && (admin.LockoutEnd is null || admin.LockoutEnd <= DateTimeOffset.UtcNow));
            if (otherActiveAdmins == 0)
            {
                TempData["Error"] = "Không thể khóa Admin cuối cùng còn hoạt động.";
                return RedirectToAction(nameof(Index));
            }
        }

        var enabledResult = await _users.SetLockoutEnabledAsync(user, true);
        if (!enabledResult.Succeeded)
        {
            TempData["Error"] = string.Join("; ", enabledResult.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Index));
        }

        var result = locked
            ? await _users.SetLockoutEndDateAsync(user, null)
            : await _users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        if (result.Succeeded)
        {
            if (locked) await _users.ResetAccessFailedCountAsync(user);
            await _users.UpdateSecurityStampAsync(user);
        }
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (locked ? $"Đã mở khóa tài khoản {user.Email}." : $"Đã khóa tài khoản {user.Email}.")
            : string.Join("; ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Index));
    }

    private async Task<IReadOnlyList<AccountRoleViewModel>> LoadAccountsAsync()
    {
        var users = await _users.Users.AsNoTracking().OrderBy(user => user.FullName).ToListAsync();
        var accounts = new List<AccountRoleViewModel>(users.Count);
        foreach (var user in users)
        {
            var roles = await _users.GetRolesAsync(user);
            accounts.Add(new AccountRoleViewModel
            {
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                RoleName = string.Join(", ", roles),
                IsLockedOut = user.LockoutEnd > DateTimeOffset.UtcNow
            });
        }
        return accounts;
    }
}
