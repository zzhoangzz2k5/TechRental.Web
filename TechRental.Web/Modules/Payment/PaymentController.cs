using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Modules.Operations;

namespace TechRental.Web.Modules.Payment;

[Route("thanh-toan")]
public sealed class PaymentController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly VnPayService _vnPayService;
    private readonly VietQrService _vietQrService;
    private readonly OrderExpirationService _expirationService;
    private readonly RentalPolicyOptions _policy;

    public PaymentController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, VnPayService vnPayService, VietQrService vietQrService, OrderExpirationService expirationService, IOptions<RentalPolicyOptions> policyOptions)
    {
        _db = db;
        _userManager = userManager;
        _vnPayService = vnPayService;
        _vietQrService = vietQrService;
        _expirationService = expirationService;
        _policy = policyOptions.Value;
    }

    [Authorize(Roles = "Customer"), HttpGet("bat-dau/{orderId:int}")]
    public async Task<IActionResult> Start(int orderId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .Where(item => item.RentalOrderId == orderId && item.RentalOrder.UserId == user.Id
                && item.RentalOrder.Status == OrderStatus.Pending
                && item.Status == PaymentStatus.Pending && item.Type == PaymentType.RentalAndDeposit)
            .OrderByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (payment is null) return NotFound();
        if (await RedirectIfExpiredAsync(payment, cancellationToken) is { } expiredRedirect) return expiredRedirect;

        return await DispatchPaymentAsync(payment, user.Id, cancellationToken);
    }

    [Authorize(Roles = "Customer"), HttpGet("khoan/{paymentId:int}")]
    public async Task<IActionResult> StartTransaction(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .SingleOrDefaultAsync(item => item.Id == paymentId && item.RentalOrder.UserId == user.Id && item.Status == PaymentStatus.Pending
                && ((item.Type == PaymentType.RentalAndDeposit && item.RentalOrder.Status == OrderStatus.Pending)
                    || (item.Type == PaymentType.Extension && item.RentalOrder.Status == OrderStatus.Renting)), cancellationToken);
        if (payment is null) return NotFound();
        if (await RedirectIfExpiredAsync(payment, cancellationToken) is { } expiredRedirect) return expiredRedirect;
        return await DispatchPaymentAsync(payment, user.Id, cancellationToken);
    }

    private async Task<IActionResult> DispatchPaymentAsync(PaymentTransaction payment, string userId, CancellationToken cancellationToken)
    {
        var orderId = payment.RentalOrderId;

        try
        {
            switch (payment.Method)
            {
                case PaymentMethod.VNPay:
                case PaymentMethod.Visa:
                    var gatewayUrl = await _vnPayService.CreatePaymentUrlAsync(payment.Id, userId, Request, payment.Method == PaymentMethod.Visa ? "INTCARD" : null, cancellationToken);
                    return View("VnPay", new VnPayPaymentViewModel
                    {
                        OrderId = orderId,
                        PaymentId = payment.Id,
                        OrderCode = payment.RentalOrder.OrderCode,
                        Amount = payment.Amount,
                        Method = payment.Method,
                        Type = payment.Type,
                        GatewayUrl = gatewayUrl,
                        PaymentDeadlineUtc = payment.Type == PaymentType.RentalAndDeposit ? _policy.GetPaymentDeadlineUtc(payment.RentalOrder) : null
                    });
                case PaymentMethod.VietQR:
                    var model = _vietQrService.CreatePaymentCode(orderId, payment.RentalOrder.OrderCode, payment.Amount, payment.Id);
                    model.PaymentDeadlineUtc = payment.Type == PaymentType.RentalAndDeposit ? _policy.GetPaymentDeadlineUtc(payment.RentalOrder) : null;
                    if (string.IsNullOrWhiteSpace(payment.MerchantReference))
                    {
                        payment.MerchantReference = $"QR{payment.Id:D10}{Guid.NewGuid():N}"[..40];
                        await _db.SaveChangesAsync(cancellationToken);
                    }
                    return View("VietQr", model);
                case PaymentMethod.Cash:
                    return View("Cash", new CashPaymentViewModel
                    {
                        OrderId = payment.RentalOrderId,
                        PaymentId = payment.Id,
                        OrderCode = payment.RentalOrder.OrderCode,
                        Amount = payment.Amount,
                        Type = payment.Type,
                        PaymentDeadlineUtc = payment.Type == PaymentType.RentalAndDeposit ? _policy.GetPaymentDeadlineUtc(payment.RentalOrder) : null
                    });
                default:
                    throw new InvalidOperationException("Phương thức thanh toán này không còn được hỗ trợ. Vui lòng chọn phương thức khác.");
            }
        }
        catch (InvalidOperationException exception)
        {
            TempData["PaymentError"] = exception.Message;
            if (payment.Type == PaymentType.Extension)
                return RedirectToAction(nameof(Extension), new { paymentId = payment.Id });
            return RedirectToAction("OrderCreated", "Booking", new { id = orderId });
        }
    }

    [Authorize(Roles = "Customer"), HttpGet("gia-han/{paymentId:int}")]
    public async Task<IActionResult> Extension(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.AsNoTracking().Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && p.RentalOrder.Status == OrderStatus.Renting
                && p.Type == PaymentType.Extension && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        return payment is null ? NotFound() : View("Extension", new ExtensionPaymentViewModel { Payment = payment });
    }

    [Authorize(Roles = "Customer"), HttpGet("chon/{paymentId:int}")]
    public async Task<IActionResult> Choose(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.AsNoTracking().Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && ((p.Type == PaymentType.RentalAndDeposit && p.RentalOrder.Status == OrderStatus.Pending)
                    || (p.Type == PaymentType.Extension && p.RentalOrder.Status == OrderStatus.Renting))
                && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        if (payment is null) return NotFound();
        if (await RedirectIfExpiredAsync(payment, cancellationToken) is { } expiredRedirect) return expiredRedirect;

        var newerPaymentId = await _db.PaymentTransactions.AsNoTracking()
            .Where(p => p.RentalOrderId == payment.RentalOrderId && p.Type == payment.Type && p.Id > payment.Id
                && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed))
            .OrderByDescending(p => p.Status == PaymentStatus.Pending)
            .ThenByDescending(p => p.Id)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (newerPaymentId.HasValue)
        {
            return RedirectToAction(nameof(Choose), new { paymentId = newerPaymentId.Value });
        }

        return View("Choose", new PaymentSelectionViewModel { Payment = payment, IsLockedToCurrentMethod = false });
    }

    [Authorize(Roles = "Customer"), HttpPost("chon/{paymentId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChooseMethod(int paymentId, PaymentMethod method, CancellationToken cancellationToken)
    {
        if (method is not (PaymentMethod.VNPay or PaymentMethod.VietQR or PaymentMethod.Visa or PaymentMethod.Cash)) return BadRequest("Phương thức thanh toán không hợp lệ.");
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && ((p.Type == PaymentType.RentalAndDeposit && p.RentalOrder.Status == OrderStatus.Pending)
                    || (p.Type == PaymentType.Extension && p.RentalOrder.Status == OrderStatus.Renting))
                && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        if (payment is null) return NotFound();
        if (await RedirectIfExpiredAsync(payment, cancellationToken) is { } expiredRedirect) return expiredRedirect;

        var targetPaymentId = await SwitchPaymentMethodAsync(payment, method, cancellationToken);
        return RedirectToAction(nameof(StartTransaction), new { paymentId = targetPaymentId });
    }

    [Authorize(Roles = "Customer"), HttpPost("da-thanh-toan/{paymentId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmCustomerPaidSubmitted(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder).ThenInclude(order => order.PaymentTransactions)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && ((p.Type == PaymentType.RentalAndDeposit && p.RentalOrder.Status == OrderStatus.Pending)
                    || (p.Type == PaymentType.Extension && p.RentalOrder.Status == OrderStatus.Renting))
                && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        if (payment is null) return RedirectToAction("MyOrders", "Booking");
        if (await RedirectIfExpiredAsync(payment, cancellationToken) is { } expiredRedirect) return expiredRedirect;

        if (payment.Status == PaymentStatus.Failed
            && !payment.RentalOrder.PaymentTransactions.Any(other => other.Type == payment.Type && other.Id > payment.Id))
        {
            payment.Status = PaymentStatus.Pending;
            payment.CompletedAtUtc = null;
        }
        payment.ProviderTransactionCode = "CUSTOMER-REPORTED-PAID";
        await _db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = $"Đã ghi nhận thông báo đã thanh toán cho đơn {payment.RentalOrder.OrderCode}. Cửa hàng sẽ kiểm tra và xác nhận đơn thuê sớm nhất.";
        return RedirectToAction("MyOrders", "Booking");
    }

    [Authorize(Roles = "Customer"), HttpPost("chon/{paymentId:int}/huy"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelPendingMethod(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && ((p.Type == PaymentType.RentalAndDeposit && p.RentalOrder.Status == OrderStatus.Pending)
                    || (p.Type == PaymentType.Extension && p.RentalOrder.Status == OrderStatus.Renting))
                && p.Status == PaymentStatus.Pending, cancellationToken);
        if (payment is null) return NotFound();
        if (await RedirectIfExpiredAsync(payment, cancellationToken) is { } expiredRedirect) return expiredRedirect;

        payment.Status = PaymentStatus.Failed;
        payment.ProviderTransactionCode = $"USER-RESELECT:{payment.Method}";
        payment.CompletedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        TempData["PaymentError"] = "Đã hủy lần thanh toán đang chờ. Bạn có thể chọn phương thức khác.";
        return RedirectToAction(nameof(Choose), new { paymentId });
    }

    private async Task<IActionResult?> RedirectIfExpiredAsync(PaymentTransaction payment, CancellationToken cancellationToken)
    {
        if (payment.Type != PaymentType.RentalAndDeposit) return null;
        if (!await _expirationService.ExpireIfNeededAsync(payment.RentalOrderId, cancellationToken)) return null;
        TempData["PaymentError"] = $"Đơn thuê đã quá thời hạn thanh toán {_policy.EffectiveUnpaidOrderTimeoutMinutes} phút và đã được tự động hủy.";
        return RedirectToAction("OrderCreated", "Booking", new { id = payment.RentalOrderId });
    }

    [Authorize(Roles = "Customer"), HttpPost("gia-han/{paymentId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> PayExtension(int paymentId, PaymentMethod method, CancellationToken cancellationToken)
    {
        if (method is not (PaymentMethod.VNPay or PaymentMethod.VietQR or PaymentMethod.Visa or PaymentMethod.Cash)) return BadRequest("Phương thức thanh toán không hợp lệ.");
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && p.RentalOrder.Status == OrderStatus.Renting
                && p.Type == PaymentType.Extension && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        if (payment is null) return NotFound();

        var targetPaymentId = await SwitchPaymentMethodAsync(payment, method, cancellationToken);
        return RedirectToAction(nameof(StartTransaction), new { paymentId = targetPaymentId });
    }

    private async Task<int> SwitchPaymentMethodAsync(PaymentTransaction payment, PaymentMethod method, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(payment.MerchantReference))
        {
            if (payment.Status == PaymentStatus.Pending)
            {
                payment.Status = PaymentStatus.Failed;
                payment.ProviderTransactionCode = $"USER-SWITCHED:{payment.Method}->{method}";
                payment.CompletedAtUtc = DateTime.UtcNow;
            }
            var replacement = new PaymentTransaction
            {
                RentalOrderId = payment.RentalOrderId,
                Amount = payment.Amount,
                Method = method,
                Type = payment.Type,
                Status = PaymentStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            };
            _db.PaymentTransactions.Add(replacement);
            await _db.SaveChangesAsync(cancellationToken);
            return replacement.Id;
        }

        if (payment.Status == PaymentStatus.Failed)
        {
            payment.Status = PaymentStatus.Pending;
            payment.ProviderTransactionCode = null;
            payment.CompletedAtUtc = null;
        }
        payment.Method = method;
        await _db.SaveChangesAsync(cancellationToken);
        return payment.Id;
    }

    [Authorize(Roles = "Customer"), HttpPost("gia-han/{paymentId:int}/chon-lai"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeExtensionMethod(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && p.RentalOrder.Status == OrderStatus.Renting
                && p.Type == PaymentType.Extension && p.Status == PaymentStatus.Pending, cancellationToken);
        if (payment is null) return NotFound();
        payment.Status = PaymentStatus.Failed;
        payment.CompletedAtUtc = DateTime.UtcNow;
        payment.ProviderTransactionCode = $"USER-RESELECT:{payment.Method}";
        await _db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Extension), new { paymentId });
    }

    [AllowAnonymous, HttpGet("vnpay-return")]
    public async Task<IActionResult> VnPayReturn(CancellationToken cancellationToken)
    {
        VnPayCallbackResult result;
        try
        {
            result = await _vnPayService.ProcessCallbackAsync(Request.Query, cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            TempData["PaymentError"] = exception.Message;
            return RedirectToAction("Index", "Home");
        }

        if (!result.IsValid || !result.OrderId.HasValue)
        {
            TempData["PaymentError"] = result.Message;
            return RedirectToAction("Index", "Home");
        }
        if (!result.IsPaid)
        {
            TempData["PaymentError"] = "Bạn đã hủy hoặc chưa hoàn tất thanh toán VNPay. Bạn có thể chọn phương thức thanh toán khác bên dưới.";
        }
        return RedirectAfterPaymentCallback(result.IsPaid, result.IsExtensionPayment, result.OrderId.Value, result.PaymentId);
    }

    private IActionResult RedirectAfterPaymentCallback(bool isPaid, bool isExtension, int orderId, int? paymentId)
    {
        if (!isPaid && paymentId.HasValue)
        {
            var targetAction = isExtension ? nameof(Extension) : nameof(Choose);
            return User.Identity?.IsAuthenticated == true
                ? RedirectToAction(targetAction, new { paymentId = paymentId.Value })
                : RedirectToAction("Login", "Auth", new { returnUrl = Url.Action(targetAction, "Payment", new { paymentId = paymentId.Value }) });
        }

        if (isExtension)
        {
            return User.Identity?.IsAuthenticated == true
                ? RedirectToAction("MyOrders", "Booking")
                : RedirectToAction("Login", "Auth", new { returnUrl = Url.Action("MyOrders", "Booking") });
        }

        return User.Identity?.IsAuthenticated == true
            ? RedirectToAction("OrderCreated", "Booking", new { id = orderId })
            : RedirectToAction("Login", "Auth", new { returnUrl = Url.Action("OrderCreated", "Booking", new { id = orderId }) });
    }

    [AllowAnonymous, HttpGet("vnpay-ipn")]
    public async Task<IActionResult> VnPayIpn(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _vnPayService.ProcessCallbackAsync(Request.Query, cancellationToken);
            var rspCode = result.AlreadyProcessed ? "02" : result.ResponseCode;
            var message = result.AlreadyProcessed ? "Order already confirmed" : result.Message;
            return Json(new { RspCode = rspCode, Message = message });
        }
        catch (InvalidOperationException exception)
        {
            return Json(new { RspCode = "99", Message = exception.Message });
        }
    }

    [Authorize(Roles = "Customer"), HttpGet("ket-qua/{orderId:int}")]
    public async Task<IActionResult> Result(int orderId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var order = await _db.RentalOrders.AsNoTracking()
            .Include(item => item.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == orderId && item.UserId == user.Id, cancellationToken);
        return order is null ? NotFound() : View(order);
    }
}
