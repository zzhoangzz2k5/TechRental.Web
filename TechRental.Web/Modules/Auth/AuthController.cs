using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Modules.Booking;
using TechRental.Web.Modules.Operations;

namespace TechRental.Web.Modules.Auth;

public sealed class AuthController : Controller
{
    private readonly RegisterService _registerService;
    private readonly ProfileKycService _profileKycService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly EmailNotifyService _emailNotifyService;
    private readonly CartService _cartService;

    public AuthController(
        RegisterService registerService,
        ProfileKycService profileKycService,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        EmailNotifyService emailNotifyService,
        CartService cartService)
    {
        _registerService = registerService;
        _profileKycService = profileKycService;
        _userManager = userManager;
        _signInManager = signInManager;
        _emailNotifyService = emailNotifyService;
        _cartService = cartService;
    }

    [AllowAnonymous, HttpGet("dang-ky")]
    public IActionResult Register() => View(new RegisterViewModel());

    [AllowAnonymous, HttpPost("dang-ky"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _registerService.RegisterCustomerAsync(model);
        if (result.Succeeded)
        {
            TempData["Success"] = "Tạo tài khoản thành công. Đăng nhập để hoàn thiện hồ sơ thuê thiết bị.";
            return RedirectToAction(nameof(Login));
        }

        AddIdentityErrors(result);
        return View(model);
    }

    [AllowAnonymous, HttpGet("dang-nhap")]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost("dang-nhap"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu chưa chính xác.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(user.UserName ?? email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (await _userManager.IsInRoleAsync(user, "Customer"))
            {
                await _cartService.MergeSessionCartIntoUserAsync(user.Id, cancellationToken);
            }
            HttpContext.Session.Clear();
            if (Url.IsLocalUrl(model.ReturnUrl)) return LocalRedirect(model.ReturnUrl!);

            if (await _userManager.IsInRoleAsync(user, "Admin") || await _userManager.IsInRoleAsync(user, "Staff"))
            {
                return RedirectToAction("Index", "AdminDashboard");
            }

            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Tài khoản tạm khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau."
            : "Email hoặc mật khẩu chưa chính xác.");
        return View(model);
    }

    [Authorize, HttpGet("ho-so")]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        return View(new ProfileViewModel
        {
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            IdentityCardNumber = user.IdentityCardNumber ?? string.Empty,
            Address = user.Address
        });
    }

    [Authorize, HttpPost("ho-so"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        var result = await _profileKycService.UpdateAsync(user, model);
        if (result.Succeeded)
        {
            TempData["Success"] = "Hồ sơ và thông tin xác minh đã được cập nhật.";
            return RedirectToAction(nameof(Profile));
        }

        AddIdentityErrors(result);
        return View(model);
    }

    [Authorize, HttpPost("dang-xuat"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous, HttpGet("tu-choi-truy-cap")]
    public IActionResult AccessDenied() => View();

    [AllowAnonymous, HttpGet("quen-mat-khau")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [AllowAnonymous, HttpPost("quen-mat-khau"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null)
        {
            var code = await _userManager.GeneratePasswordResetTokenAsync(user);
            var link = Url.Action(nameof(ResetPassword), "Auth", new { email = user.Email, code }, Request.Scheme);
            if (!string.IsNullOrWhiteSpace(link))
            {
                var sent = await _emailNotifyService.SendPasswordResetAsync(user, link, cancellationToken);
                if (sent)
                {
                    TempData["ResetSuccess"] = $"Đã gửi hướng dẫn đặt lại mật khẩu tới {user.Email}. Vui lòng kiểm tra hộp thư (kể cả mục Spam).";
                }
                else
                {
                    TempData["ResetRequested"] = "Hệ thống chưa cấu hình máy chủ gửi email (SMTP). Bạn có thể sử dụng liên kết đặt lại mật khẩu trực tiếp bên dưới:";
                    TempData["ResetFallbackLink"] = link;
                }
                return RedirectToAction(nameof(ForgotPassword));
            }
        }
        TempData["ResetRequested"] = "Nếu email đã đăng ký, hướng dẫn đặt lại mật khẩu sẽ được gửi đến hộp thư.";
        return RedirectToAction(nameof(ForgotPassword));
    }

    [AllowAnonymous, HttpGet("quen-mat-khau/dat-lai")]
    public IActionResult ResetPassword(string? email, string? code) =>
        string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code)
            ? RedirectToAction(nameof(ForgotPassword))
            : View(new ResetPasswordViewModel { Email = email, Code = code });

    [AllowAnonymous, HttpPost("quen-mat-khau/dat-lai"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Liên kết đặt lại không hợp lệ hoặc đã hết hạn.");
            return View(model);
        }
        var result = await _userManager.ResetPasswordAsync(user, model.Code, model.Password);
        if (result.Succeeded)
        {
            TempData["Success"] = "Mật khẩu đã được đặt lại. Bạn có thể đăng nhập bằng mật khẩu mới.";
            return RedirectToAction(nameof(Login));
        }
        AddIdentityErrors(result);
        return View(model);
    }

    [Authorize, HttpGet("ho-so/doi-mat-khau")]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [Authorize, HttpPost("ho-so/doi-mat-khau"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (result.Succeeded)
        {
            await _signInManager.RefreshSignInAsync(user);
            TempData["Success"] = "Đã đổi mật khẩu thành công.";
            return RedirectToAction(nameof(Profile));
        }
        AddIdentityErrors(result);
        return View(model);
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            var message = error.Code switch
            {
                "DuplicateUserName" or "DuplicateEmail" => "Email này đã được đăng ký.",
                "PasswordTooShort" => "Mật khẩu phải có ít nhất 8 ký tự.",
                "PasswordRequiresDigit" => "Mật khẩu phải chứa ít nhất một chữ số (0–9).",
                "PasswordRequiresUpper" => "Mật khẩu phải chứa ít nhất một chữ hoa (A–Z).",
                "PasswordRequiresLower" => "Mật khẩu phải chứa ít nhất một chữ thường (a–z).",
                "PasswordMismatch" => "Mật khẩu hiện tại chưa chính xác.",
                "InvalidToken" => "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.",
                _ => error.Description
            };
            ModelState.AddModelError(string.Empty, message);
        }
    }
}
