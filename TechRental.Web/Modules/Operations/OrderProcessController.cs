using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Modules.Booking;
using TechRental.Web.Modules.Payment;

namespace TechRental.Web.Modules.Operations;

[Authorize(Roles = "Admin,Staff"), Route("quan-tri/don-hang")]
public sealed class OrderProcessController : Controller
{
    private readonly OrderProcessService _orderService;
    private readonly RefundService _refundService;
    private readonly ExtendRentalService _extendRentalService;
    private readonly HandoverPrintService _handoverPrintService;
    private readonly ApplicationDbContext _db;
    private readonly CashPaymentService _cashPaymentService;

    public OrderProcessController(OrderProcessService orderService, RefundService refundService, ExtendRentalService extendRentalService, HandoverPrintService handoverPrintService, ApplicationDbContext db, CashPaymentService cashPaymentService)
    {
        _orderService = orderService;
        _refundService = refundService;
        _extendRentalService = extendRentalService;
        _handoverPrintService = handoverPrintService;
        _db = db;
        _cashPaymentService = cashPaymentService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(OrderStatus? status, string? searchText, int page = 1, CancellationToken cancellationToken = default)
    {
        ViewBag.SelectedStatus = status;
        ViewBag.Statuses = Enum.GetValues<OrderStatus>();
        ViewBag.SearchText = searchText?.Trim();
        return View(await _orderService.GetOrdersAsync(status, page, cancellationToken, searchText));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetOrderAsync(id, cancellationToken);
        return order is null ? NotFound() : View(order);
    }

    [HttpPost("{id:int}/xac-nhan"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int id, CancellationToken cancellationToken)
    {
        try { await _orderService.ConfirmAsync(id, cancellationToken); TempData["Success"] = "Đơn đã được xác nhận."; }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:int}/huy"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        var order = await _db.RentalOrders.Include(item => item.PaymentTransactions).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (order is null) return NotFound();
        if (order.Status is not (OrderStatus.Pending or OrderStatus.Confirmed))
            TempData["Error"] = "Chỉ có thể hủy đơn chưa bàn giao thiết bị.";
        else
        {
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
                payment.MerchantReference = null;
                payment.ProviderTransactionCode = "STAFF-CANCELLED-ORDER";
                payment.CompletedAtUtc = DateTime.UtcNow;
            }
            order.Status = OrderStatus.Cancelled;
            await _db.SaveChangesAsync(cancellationToken);
            TempData["Success"] = refundableAmount > 0
                ? "Đã hủy đơn chưa bàn giao, mở lại lịch và tạo giao dịch hoàn tiền chờ cửa hàng xử lý."
                : "Đã hủy đơn chưa bàn giao; thiết bị được mở lại lịch.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("giao-dich/{paymentId:int}/da-nhan"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPaymentReceived(int paymentId, int orderId, CancellationToken cancellationToken)
    {
        try
        {
            var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            await _cashPaymentService.RecordAtCounterAsync(paymentId, staffId, cancellationToken);
            TempData["Success"] = "Đã ghi nhận khoản thanh toán và lưu người thực hiện.";
        }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    [HttpGet("{id:int}/ban-giao")]
    public async Task<IActionResult> Handover(int id, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetOrderAsync(id, cancellationToken);
        if (order is null) return NotFound();
        var model = new OrderInspectionViewModel
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            DueDate = order.EndDate,
            Checklist = order.Details.SelectMany(detail => detail.AccessoryChecklists).Select(item => new ChecklistRowViewModel
            {
                ChecklistId = item.Id,
                AccessoryName = item.AccessoryName,
                ExpectedQuantity = item.ExpectedQuantity,
                Quantity = item.ExpectedQuantity
            }).ToList()
        };
        return View(model);
    }

    [HttpPost("{id:int}/ban-giao"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Handover(int id, OrderInspectionViewModel model, CancellationToken cancellationToken)
    {
        // Keep the order id even if route generation on a stale checklist posts /0/ban-giao.
        if (id <= 0) id = model.OrderId;
        if (id <= 0) return BadRequest("Không xác định được đơn cần bàn giao.");
        model.OrderId = id;
        try
        {
            var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            await _refundService.CompleteHandoverAsync(id, staffId, model.Checklist.Select(item => new OrderChecklistInput { ChecklistId = item.ChecklistId, Quantity = item.Quantity }).ToList(), cancellationToken);
            TempData["Success"] = "Đã hoàn tất checklist bàn giao và chuyển đơn sang trạng thái đang thuê.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            return View(model);
        }
    }

    [HttpGet("{id:int}/nhan-tra")]
    public async Task<IActionResult> Return(int id, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetOrderAsync(id, cancellationToken);
        if (order is null) return NotFound();
        return View(new OrderInspectionViewModel
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            DueDate = order.EndDate,
            Checklist = order.Details.SelectMany(detail => detail.AccessoryChecklists).Select(item => new ChecklistRowViewModel
            {
                ChecklistId = item.Id,
                AccessoryName = item.AccessoryName,
                ExpectedQuantity = item.HandedOverQuantity,
                Quantity = item.HandedOverQuantity
            }).ToList()
        });
    }

    [HttpPost("{id:int}/nhan-tra"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id, OrderInspectionViewModel model, CancellationToken cancellationToken)
    {
        try
        {
            var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var result = await _refundService.RecordReturnAsync(id, staffId, model.Checklist.Select(item => new OrderChecklistInput
            {
                ChecklistId = item.ChecklistId,
                Quantity = item.Quantity,
                DamageFee = item.DamageFee,
                ConditionNote = item.ConditionNote
            }).ToList(), cancellationToken);
            TempData["Success"] = $"Đã ghi nhận trả máy. Trễ hạn: {result.LateFee:N0}đ · Hư hỏng/thất lạc: {result.DamageFee:N0}đ · Hoàn cọc: {result.Refund:N0}đ · Phí còn phải thu: {result.ExtraPenalty:N0}đ.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            return View(model);
        }
    }

    [HttpPost("giao-dich/{paymentId:int}/tat-toan"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Settle(int paymentId, int orderId, CancellationToken cancellationToken)
    {
        try { await _refundService.SettleAsync(paymentId, cancellationToken); TempData["Success"] = "Đã ghi nhận hoàn cọc/phí phạt. Trạng thái đơn được cập nhật."; }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    [HttpPost("{id:int}/hoan-coc"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordDepositRefund(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _refundService.RecordDepositRefundAsync(id, cancellationToken);
            TempData["Success"] = "Đã ghi nhận hoàn cọc cho đơn thuê.";
        }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("gia-han")]
    public async Task<IActionResult> Extensions(CancellationToken cancellationToken)
    {
        var requests = await _db.RentalExtensionRequests.AsNoTracking()
            .Include(request => request.RentalOrder).ThenInclude(order => order.User)
            .Include(request => request.RentalOrder).ThenInclude(order => order.PaymentTransactions)
            .OrderByDescending(request => request.RequestedAtUtc)
            .ToListAsync(cancellationToken);
        var rows = requests.Select(request => new ExtensionRequestAdminRow
        {
            Request = request,
            Payment = request.Status == ExtensionRequestStatus.Approved && request.DecidedAtUtc.HasValue
                ? request.RentalOrder.PaymentTransactions
                    .Where(payment => payment.Type == PaymentType.Extension && payment.Amount == request.QuotedAmount
                        && payment.CreatedAtUtc >= request.RequestedAtUtc && payment.CreatedAtUtc <= request.DecidedAtUtc.Value.AddSeconds(2))
                    .OrderBy(payment => payment.CreatedAtUtc)
                    .FirstOrDefault()
                : null
        }).ToList();
        return View(rows);
    }

    [HttpPost("gia-han/{requestId:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DecideExtension(int requestId, bool approve, string? staffNote, CancellationToken cancellationToken)
    {
        try { await _extendRentalService.DecideAsync(requestId, approve, staffNote, cancellationToken); TempData["Success"] = approve ? "Đã duyệt gia hạn và tạo khoản thanh toán." : "Đã từ chối yêu cầu gia hạn."; }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Extensions));
    }

    [HttpGet("{id:int}/hop-dong")]
    public async Task<IActionResult> Contract(int id, CancellationToken cancellationToken)
    {
        var model = await _handoverPrintService.GetDocumentAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }
}
