using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Modules.Operations;

namespace TechRental.Web.Modules.Booking;

[Route("gio-hang")]
public sealed class BookingController : Controller
{
    private readonly CartService _cartService;
    private readonly OrderService _orderService;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ExtendRentalService _extendRentalService;
    private readonly OrderExpirationService _expirationService;

    public BookingController(CartService cartService, OrderService orderService, ApplicationDbContext db, UserManager<ApplicationUser> userManager, ExtendRentalService extendRentalService, OrderExpirationService expirationService)
    {
        _cartService = cartService;
        _orderService = orderService;
        _db = db;
        _userManager = userManager;
        _extendRentalService = extendRentalService;
        _expirationService = expirationService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Cart(CancellationToken cancellationToken)
    {
        if (IsInternalAccount) return RedirectToAction("Index", "Catalog");
        return View(await _cartService.GetCartAsync(cancellationToken));
    }

    [HttpPost("them"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(int productId, int quantity, DateTime? startDate, DateTime? endDate, CancellationToken cancellationToken)
    {
        if (IsInternalAccount) return RedirectToAction("Index", "Catalog");
        try
        {
            await _cartService.AddAsync(productId, quantity, startDate, endDate, cancellationToken);
            TempData["Success"] = "Đã thêm thiết bị vào giỏ thuê.";
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or KeyNotFoundException)
        {
            TempData["Error"] = exception.Message;
        }
        return RedirectToAction(nameof(Cart));
    }

    [HttpPost("so-luong"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCartQuantity(int productId, int quantity, CancellationToken cancellationToken)
    {
        if (IsInternalAccount) return RedirectToAction("Index", "Catalog");
        try { await _cartService.UpdateQuantityAsync(productId, quantity, cancellationToken); }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or KeyNotFoundException) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Cart));
    }

    [HttpPost("xoa/{productId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveFromCart(int productId, CancellationToken cancellationToken)
    {
        if (IsInternalAccount) return RedirectToAction("Index", "Catalog");
        await _cartService.RemoveAsync(productId, cancellationToken);
        return RedirectToAction(nameof(Cart));
    }

    private bool IsInternalAccount => User.Identity?.IsAuthenticated == true
        && (User.IsInRole("Admin") || User.IsInRole("Staff"));

    [Authorize(Roles = "Customer"), HttpGet("thanh-toan")]
    public async Task<IActionResult> Checkout(DateTime? startDate, DateTime? endDate, string? couponCode, CancellationToken cancellationToken)
    {
        var cart = await _cartService.GetCartAsync(cancellationToken);
        if (cart.Items.Count == 0) return RedirectToAction(nameof(Cart));
        var savedRange = await _cartService.GetDateRangeAsync(cancellationToken);
        if (startDate.HasValue && endDate.HasValue) await _cartService.RememberDateRangeAsync(startDate.Value, endDate.Value, cancellationToken);
        startDate ??= savedRange?.StartDate;
        endDate ??= savedRange?.EndDate;
        var user = await _userManager.GetUserAsync(User);
        var model = new CheckoutViewModel { Cart = cart, StartDate = startDate, EndDate = endDate, CouponCode = couponCode, NotificationEmail = user?.Email ?? string.Empty };
        if (startDate.HasValue && endDate.HasValue)
        {
            try { model.Quote = await _orderService.GetQuoteAsync(model, cancellationToken); }
            catch (InvalidOperationException exception) { model.CouponMessage = exception.Message; }
        }
        return View(model);
    }

    [Authorize(Roles = "Customer"), HttpGet("bao-gia")]
    public async Task<IActionResult> Quote(DateTime? startDate, DateTime? endDate, DepositOption depositOption, string? couponCode, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(depositOption))
            return BadRequest(new { message = "Hình thức đặt cọc không hợp lệ." });
        try
        {
            var model = new CheckoutViewModel { StartDate = startDate, EndDate = endDate, DepositOption = depositOption, CouponCode = couponCode };
            var quote = await _orderService.GetQuoteAsync(model, cancellationToken);
            return Json(new
            {
                rentalDays = quote.RentalDays,
                rentalSubtotal = quote.RentalSubtotal,
                tierDiscount = quote.TierDiscountAmount,
                couponDiscount = quote.CouponDiscountAmount,
                totalAmount = quote.TotalAmount,
                depositAmount = quote.DepositAmount,
                bookingFeeAmount = quote.BookingFeeAmount,
                amountDueOnline = quote.AmountDueOnline,
                couponCode = quote.CouponCode
            });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [Authorize(Roles = "Customer"), HttpPost("thanh-toan"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutViewModel model, CancellationToken cancellationToken)
    {
        model.Cart = await _cartService.GetCartAsync(cancellationToken);
        if (!Enum.IsDefined(model.DepositOption) || !Enum.IsDefined(model.PaymentMethod))
        {
            ModelState.AddModelError(string.Empty, "Hình thức đặt cọc hoặc thanh toán không hợp lệ.");
        }
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        if (!string.Equals(model.NotificationEmail.Trim(), user.Email, StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.NotificationEmail), "Gmail nhận thông báo phải trùng với Gmail đã đăng ký trong tài khoản.");
            return View(model);
        }
        try
        {
            var order = await _orderService.CreateAsync(user.Id, model, cancellationToken);
            return RedirectToAction(nameof(OrderCreated), new { id = order.Id });
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            return View(model);
        }
    }

    [Authorize(Roles = "Customer"), HttpGet("don-hang/{id:int}")]
    public async Task<IActionResult> OrderCreated(int id, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        await _expirationService.ExpireIfNeededAsync(id, cancellationToken);
        var order = await _db.RentalOrders.AsNoTracking()
            .Include(item => item.Details).ThenInclude(detail => detail.Product)
            .Include(item => item.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == user.Id, cancellationToken);
        return order is null ? NotFound() : View(order);
    }

    [Authorize(Roles = "Customer"), HttpGet("don-cua-toi")]
    public async Task<IActionResult> MyOrders(CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        await _expirationService.CancelExpiredOrdersAsync(cancellationToken);
        var orders = await _db.RentalOrders.AsNoTracking()
            .Where(order => order.UserId == user.Id)
            .Include(order => order.Details).ThenInclude(detail => detail.Product)
            .Include(order => order.ExtensionRequests)
            .Include(order => order.PaymentTransactions)
            .OrderByDescending(order => order.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        return View(orders);
    }

    [Authorize(Roles = "Customer"), HttpPost("gia-han/{orderId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestExtension(int orderId, DateTime requestedEndDate, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        try
        {
            var request = await _extendRentalService.RequestAsync(user.Id, orderId, requestedEndDate, cancellationToken);
            TempData["Success"] = $"Đã gửi yêu cầu gia hạn đến {request.RequestedEndDate:dd/MM/yyyy}. Cửa hàng sẽ kiểm tra lịch và phản hồi.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }
        return RedirectToAction(nameof(MyOrders));
    }

    [Authorize(Roles = "Customer"), HttpPost("don-hang/{id:int}/huy"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(int id, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var order = await _db.RentalOrders.Include(item => item.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == user.Id, cancellationToken);
        if (order is null) return NotFound();
        if (order.Status != OrderStatus.Pending)
        {
            TempData["Error"] = "Chỉ có thể tự hủy đơn đang chờ cửa hàng xác nhận.";
            return RedirectToAction(nameof(MyOrders));
        }
        var paidTransactions = order.PaymentTransactions.Where(payment => payment.Status == PaymentStatus.Succeeded
            && payment.Type is PaymentType.RentalAndDeposit or PaymentType.RemainingBalance).ToList();
        var refundableAmount = paidTransactions.Sum(payment => payment.Amount);
        if (refundableAmount > 0)
        {
            order.RefundAmount = refundableAmount;
            order.PaymentTransactions.Add(new PaymentTransaction
            {
                Amount = refundableAmount,
                Method = paidTransactions[0].Method,
                Type = PaymentType.Refund,
                Status = PaymentStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });
        }
        foreach (var payment in order.PaymentTransactions.Where(payment => payment.Status == PaymentStatus.Pending))
        {
            if (payment.Type == PaymentType.Refund) continue;
            payment.Status = PaymentStatus.Failed;
            payment.ProviderTransactionCode = "USER-CANCELLED-ORDER";
            payment.CompletedAtUtc = DateTime.UtcNow;
        }
        order.Status = OrderStatus.Cancelled;
        await _db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = refundableAmount > 0
            ? "Đơn đã hủy, lịch thiết bị được giải phóng và khoản hoàn tiền đã chuyển vào danh sách xử lý tại cửa hàng."
            : "Đơn đã được hủy và thiết bị được trả lại lịch khả dụng.";
        return RedirectToAction(nameof(MyOrders));
    }
}
