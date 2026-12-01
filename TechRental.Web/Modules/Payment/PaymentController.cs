using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Payment;

[Route("thanh-toan")]
public sealed class PaymentController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly VnPayService _vnPayService;
    private readonly VietQrService _vietQrService;
    private readonly MomoService _momoService;

    public PaymentController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, VnPayService vnPayService, VietQrService vietQrService, MomoService momoService)
    {
        _db = db;
        _userManager = userManager;
        _vnPayService = vnPayService;
        _vietQrService = vietQrService;
        _momoService = momoService;
    }

    [Authorize(Roles = "Customer"), HttpGet("bat-dau/{orderId:int}")]
    public async Task<IActionResult> Start(int orderId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .SingleOrDefaultAsync(item => item.RentalOrderId == orderId && item.RentalOrder.UserId == user.Id
                && item.Status == PaymentStatus.Pending && item.Type == PaymentType.RentalAndDeposit, cancellationToken);
        if (payment is null) return NotFound();

        return await DispatchPaymentAsync(payment, user.Id, cancellationToken);
    }

    [Authorize(Roles = "Customer"), HttpGet("khoan/{paymentId:int}")]
    public async Task<IActionResult> StartTransaction(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .SingleOrDefaultAsync(item => item.Id == paymentId && item.RentalOrder.UserId == user.Id && item.Status == PaymentStatus.Pending
                && (item.Type == PaymentType.RentalAndDeposit || item.Type == PaymentType.Extension), cancellationToken);
        if (payment is null) return NotFound();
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
                    return Redirect(await _vnPayService.CreatePaymentUrlAsync(payment.Id, userId, Request, null, cancellationToken));
                case PaymentMethod.Visa:
                    return Redirect(await _vnPayService.CreatePaymentUrlAsync(payment.Id, userId, Request, "INTCARD", cancellationToken));
                case PaymentMethod.MoMo:
                    return Redirect(await _momoService.CreatePaymentUrlAsync(payment.Id, userId,
                        _momoService.BuildCallbackUrl(Request),
                        _momoService.BuildCallbackUrl(Request, ipn: true), cancellationToken));
                case PaymentMethod.VietQR:
                    var model = _vietQrService.CreatePaymentCode(orderId, payment.RentalOrder.OrderCode, payment.Amount, payment.Id);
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
                        OrderCode = payment.RentalOrder.OrderCode,
                        Amount = payment.Amount,
                        Type = payment.Type
                    });
                default:
                    return BadRequest("Phương thức thanh toán không hợp lệ.");
            }
        }
        catch (InvalidOperationException exception)
        {
            TempData["PaymentError"] = exception.Message;
            return RedirectToAction("OrderCreated", "Booking", new { id = orderId });
        }
    }

    [Authorize(Roles = "Customer"), HttpGet("gia-han/{paymentId:int}")]
    public async Task<IActionResult> Extension(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.AsNoTracking().Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id && p.Type == PaymentType.Extension && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        return payment is null ? NotFound() : View("Extension", new ExtensionPaymentViewModel { Payment = payment });
    }

    [Authorize(Roles = "Customer"), HttpGet("chon/{paymentId:int}")]
    public async Task<IActionResult> Choose(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.AsNoTracking().Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && (p.Type == PaymentType.RentalAndDeposit || p.Type == PaymentType.Extension)
                && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        if (payment is null) return NotFound();
        var isLocked = payment.Status == PaymentStatus.Pending && payment.Method != PaymentMethod.Cash
            && !string.IsNullOrWhiteSpace(payment.MerchantReference);
        return View("Choose", new PaymentSelectionViewModel { Payment = payment, IsLockedToCurrentMethod = isLocked });
    }

    [Authorize(Roles = "Customer"), HttpPost("chon/{paymentId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChooseMethod(int paymentId, PaymentMethod method, CancellationToken cancellationToken)
    {
        if (method is not (PaymentMethod.VNPay or PaymentMethod.VietQR or PaymentMethod.MoMo or PaymentMethod.Visa or PaymentMethod.Cash)) return BadRequest("Phương thức thanh toán không hợp lệ.");
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && (p.Type == PaymentType.RentalAndDeposit || p.Type == PaymentType.Extension)
                && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        if (payment is null) return NotFound();
        if (payment.Status == PaymentStatus.Pending && payment.Method != PaymentMethod.Cash
            && !string.IsNullOrWhiteSpace(payment.MerchantReference) && payment.Method != method)
        {
            TempData["PaymentError"] = "Giao dịch trước vẫn đang chờ cổng thanh toán. Hãy quay lại từ cổng để hoàn tất hoặc hủy trước khi đổi cách khác.";
            return RedirectToAction(nameof(Choose), new { paymentId });
        }
        if (payment.Status == PaymentStatus.Failed)
        {
            payment.Status = PaymentStatus.Pending;
            payment.MerchantReference = null;
            payment.ProviderTransactionCode = null;
            payment.CompletedAtUtc = null;
        }
        payment.Method = method;
        await _db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(StartTransaction), new { paymentId });
    }

    [Authorize(Roles = "Customer"), HttpPost("chon/{paymentId:int}/huy"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelPendingMethod(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id
                && (p.Type == PaymentType.RentalAndDeposit || p.Type == PaymentType.Extension)
                && p.Status == PaymentStatus.Pending, cancellationToken);
        if (payment is null) return NotFound();

        payment.Status = PaymentStatus.Failed;
        payment.MerchantReference = null;
        payment.ProviderTransactionCode = $"USER-RESELECT:{payment.Method}";
        payment.CompletedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        TempData["PaymentError"] = "Đã hủy lần thanh toán đang chờ. Bạn có thể chọn phương thức khác.";
        return RedirectToAction(nameof(Choose), new { paymentId });
    }

    [Authorize(Roles = "Customer"), HttpPost("gia-han/{paymentId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> PayExtension(int paymentId, PaymentMethod method, CancellationToken cancellationToken)
    {
        if (method is not (PaymentMethod.VNPay or PaymentMethod.VietQR or PaymentMethod.MoMo or PaymentMethod.Visa or PaymentMethod.Cash)) return BadRequest("Phương thức thanh toán không hợp lệ.");
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id && p.Type == PaymentType.Extension && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Failed), cancellationToken);
        if (payment is null) return NotFound();
        if (payment.Status == PaymentStatus.Pending && payment.Method != PaymentMethod.Cash && !string.IsNullOrWhiteSpace(payment.MerchantReference) && payment.Method != method)
        {
            TempData["Error"] = "Bạn đã bắt đầu thanh toán bằng phương thức này. Hãy hoàn tất hoặc chờ giao dịch thất bại rồi mới chọn cách khác.";
            return RedirectToAction(nameof(Extension), new { paymentId });
        }
        if (payment.Status == PaymentStatus.Failed)
        {
            payment.Status = PaymentStatus.Pending;
            payment.MerchantReference = null;
            payment.ProviderTransactionCode = null;
            payment.CompletedAtUtc = null;
        }
        payment.Method = method;
        if (method == PaymentMethod.VietQR)
            payment.MerchantReference ??= $"EXT{payment.Id:D10}{Guid.NewGuid():N}"[..40];
        await _db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(StartTransaction), new { paymentId = payment.Id });
    }

    [Authorize(Roles = "Customer"), HttpPost("gia-han/{paymentId:int}/chon-lai"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeExtensionMethod(int paymentId, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == user.Id && p.Type == PaymentType.Extension && p.Status == PaymentStatus.Pending, cancellationToken);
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
        var result = await _vnPayService.ProcessCallbackAsync(Request.Query, cancellationToken);
        if (!result.IsValid || !result.OrderId.HasValue)
        {
            TempData["PaymentError"] = result.Message;
            return RedirectToAction("Index", "Home");
        }

        if (User.Identity?.IsAuthenticated != true)
        {
            return RedirectToAction("Login", "Auth", new { returnUrl = Url.Action("OrderCreated", "Booking", new { id = result.OrderId.Value }) });
        }
        return RedirectToAction("OrderCreated", "Booking", new { id = result.OrderId.Value });
    }

    [AllowAnonymous, HttpGet("momo-return")]
    public async Task<IActionResult> MomoReturn(CancellationToken cancellationToken)
    {
        var reference = Request.Query["orderId"].ToString();
        var payment = await _db.PaymentTransactions.AsNoTracking().Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.MerchantReference == reference, cancellationToken);
        if (payment is null) return RedirectToAction("Index", "Home");
        if (long.TryParse(Request.Query["amount"], out var amount)
            && long.TryParse(Request.Query["transId"], out var transactionId)
            && long.TryParse(Request.Query["responseTime"], out var responseTime)
            && int.TryParse(Request.Query["resultCode"], out var resultCode))
        {
            var notification = new MomoNotification
            {
                PartnerCode = Request.Query["partnerCode"].ToString(),
                OrderId = reference,
                RequestId = Request.Query["requestId"].ToString(),
                Amount = amount,
                OrderInfo = Request.Query["orderInfo"].ToString(),
                OrderType = Request.Query["orderType"].ToString(),
                TransId = transactionId,
                ResultCode = resultCode,
                Message = Request.Query["message"].ToString(),
                PayType = Request.Query["payType"].ToString(),
                ResponseTime = responseTime,
                ExtraData = Request.Query["extraData"].ToString(),
                Signature = Request.Query["signature"].ToString()
            };
            await _momoService.ProcessIpnAsync(notification, cancellationToken);
        }
        if (payment.Type == PaymentType.Extension)
            return RedirectToAction("MyOrders", "Booking");
        if (User.Identity?.IsAuthenticated != true)
            return RedirectToAction("Login", "Auth", new { returnUrl = Url.Action("OrderCreated", "Booking", new { id = payment.RentalOrderId }) });
        return RedirectToAction("OrderCreated", "Booking", new { id = payment.RentalOrderId });
    }

    [AllowAnonymous, HttpPost("momo-ipn")]
    public async Task<IActionResult> MomoIpn([FromBody] MomoNotification notification, CancellationToken cancellationToken)
    {
        var accepted = await _momoService.ProcessIpnAsync(notification, cancellationToken);
        return accepted ? NoContent() : BadRequest(new { message = "Invalid notification" });
    }

    [AllowAnonymous, HttpGet("vnpay-ipn")]
    public async Task<IActionResult> VnPayIpn(CancellationToken cancellationToken)
    {
        var result = await _vnPayService.ProcessCallbackAsync(Request.Query, cancellationToken);
        return Json(new { RspCode = result.ResponseCode, Message = result.Message });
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
