using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain;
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
    private readonly EmailNotifyService _emailNotifyService;
    private readonly IRazorViewEngine _viewEngine;
    private readonly ITempDataProvider _tempDataProvider;
    private readonly IModelMetadataProvider _metadataProvider;
    private readonly RentalPolicyOptions _policy;
    private readonly ILogger<OrderProcessController> _logger;

    public OrderProcessController(OrderProcessService orderService, RefundService refundService, ExtendRentalService extendRentalService, HandoverPrintService handoverPrintService, ApplicationDbContext db, CashPaymentService cashPaymentService, EmailNotifyService emailNotifyService, IRazorViewEngine viewEngine, ITempDataProvider tempDataProvider, IModelMetadataProvider metadataProvider, IOptions<RentalPolicyOptions> policyOptions, ILogger<OrderProcessController> logger)
    {
        _orderService = orderService;
        _refundService = refundService;
        _extendRentalService = extendRentalService;
        _handoverPrintService = handoverPrintService;
        _db = db;
        _cashPaymentService = cashPaymentService;
        _emailNotifyService = emailNotifyService;
        _viewEngine = viewEngine;
        _tempDataProvider = tempDataProvider;
        _metadataProvider = metadataProvider;
        _policy = policyOptions.Value;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(OrderStatus? status, string? searchText, int page = 1, bool overdueOnly = false, CancellationToken cancellationToken = default)
    {
        ViewBag.SelectedStatus = overdueOnly ? OrderStatus.Renting : status;
        ViewBag.OverdueOnly = overdueOnly;
        ViewBag.Statuses = Enum.GetValues<OrderStatus>();
        ViewBag.SearchText = searchText?.Trim();
        return View(await _orderService.GetOrdersAsync(status, page, cancellationToken, searchText, overdueOnly));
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
        try
        {
            await _orderService.ConfirmAsync(id, cancellationToken);
            var order = await _orderService.GetOrderAsync(id, cancellationToken);
            if (order is not null)
            {
                var contract = await _handoverPrintService.GetDocumentAsync(id, cancellationToken);
                var sent = false;
                if (contract is not null)
                {
                    try
                    {
                        var contractHtml = await RenderContractHtmlAsync(contract);
                        var contractPdf = await RentalContractPdfGenerator.GenerateAsync(contractHtml, cancellationToken);
                        sent = await _emailNotifyService.SendOrderApprovedAsync(order.User, order, contractPdf, cancellationToken);
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        _logger.LogError(exception, "Order {OrderCode} was confirmed, but the A4 contract email could not be generated or sent.", order.OrderCode);
                    }
                }
                TempData["Success"] = sent ? "Đơn đã được xác nhận và Gmail khách đã nhận hợp đồng PDF A4." : "Đơn đã được xác nhận nhưng chưa gửi được email. Kiểm tra cấu hình SMTP và nhật ký ứng dụng.";
            }
            else TempData["Success"] = "Đơn đã được xác nhận.";
        }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<string> RenderContractHtmlAsync(HandoverDocumentViewModel model)
    {
        var viewPath = "/Views/OrderProcess/Contract.cshtml";
        var viewResult = _viewEngine.GetView(executingFilePath: null, viewPath, isMainPage: false);
        if (!viewResult.Success) throw new InvalidOperationException($"Không tìm thấy mẫu hợp đồng {viewPath}.");
        await using var writer = new StringWriter();
        var viewData = new ViewDataDictionary<HandoverDocumentViewModel>(_metadataProvider, new ModelStateDictionary()) { Model = model };
        var tempData = new TempDataDictionary(HttpContext, _tempDataProvider);
        var viewContext = new ViewContext(ControllerContext, viewResult.View, viewData, tempData, writer, new HtmlHelperOptions());
        await viewResult.View.RenderAsync(viewContext);
        return writer.ToString();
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
                payment.ProviderTransactionCode = "STAFF-CANCELLED-ORDER";
                payment.CompletedAtUtc = DateTime.UtcNow;
            }
            order.Status = OrderStatus.Cancelled;
            await _db.SaveChangesAsync(cancellationToken);
            var customer = await _db.Users.SingleOrDefaultAsync(user => user.Id == order.UserId, cancellationToken);
            var rejectionNotified = customer is not null && await _emailNotifyService.SendOrderRejectedAsync(customer, order, cancellationToken);
            TempData["Success"] = refundableAmount > 0
                ? $"Đã từ chối đơn, mở lại lịch và tạo giao dịch hoàn tiền chờ xử lý. {(rejectionNotified ? "Đã gửi email cho khách." : "Chưa gửi được email; kiểm tra cấu hình SMTP.")}"
                : $"Đã từ chối đơn; thiết bị được mở lại lịch. {(rejectionNotified ? "Đã gửi email cho khách." : "Chưa gửi được email; kiểm tra cấu hình SMTP.")}";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("giao-dich/{paymentId:int}/da-nhan"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPaymentReceived(int paymentId, int orderId, CancellationToken cancellationToken)
    {
        var resolvedOrderId = await _db.PaymentTransactions.AsNoTracking()
            .Where(item => item.Id == paymentId)
            .Select(item => (int?)item.RentalOrderId)
            .SingleOrDefaultAsync(cancellationToken) ?? orderId;
        try
        {
            var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            await _cashPaymentService.RecordAtCounterAsync(paymentId, staffId, cancellationToken);
            TempData["Success"] = "Đã ghi nhận khoản thanh toán và lưu người thực hiện.";
        }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id = resolvedOrderId });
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
            if (string.IsNullOrWhiteSpace(model.OrderCode))
            {
                var order = await _orderService.GetOrderAsync(id, cancellationToken);
                if (order is not null) { model.OrderCode = order.OrderCode; model.DueDate = order.EndDate; }
            }
            ModelState.AddModelError(string.Empty, exception.Message);
            return View(model);
        }
    }

    [HttpGet("{id:int}/nhan-tra")]
    public async Task<IActionResult> Return(int id, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetOrderAsync(id, cancellationToken);
        if (order is null) return NotFound();
        var (lateDays, dailyLateFee, estimatedLateFee) = _policy.CalculateOverdue(order);
        return View(new OrderInspectionViewModel
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            CustomerName = order.User?.FullName ?? string.Empty,
            DueDate = order.EndDate,
            DepositAmount = order.DepositAmount,
            DefaultDamageFee = _policy.DefaultDamageFee,
            LateDays = lateDays,
            DailyLateFee = dailyLateFee,
            EstimatedLateFee = estimatedLateFee,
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
        if (id <= 0) id = model.OrderId;
        if (id <= 0) return BadRequest("Không xác định được đơn cần nhận trả.");
        model.OrderId = id;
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
            var order = await _orderService.GetOrderAsync(id, cancellationToken);
            if (order is not null)
            {
                model.OrderCode = order.OrderCode;
                model.CustomerName = order.User?.FullName ?? string.Empty;
                model.DueDate = order.EndDate;
                model.DepositAmount = order.DepositAmount;
                model.DefaultDamageFee = _policy.DefaultDamageFee;
                (model.LateDays, model.DailyLateFee, model.EstimatedLateFee) = _policy.CalculateOverdue(order);
            }
            ModelState.AddModelError(string.Empty, exception.Message);
            return View(model);
        }
    }

    [HttpPost("{id:int}/nhac-tra"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SendReturnNotice(int id, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetOrderAsync(id, cancellationToken);
        if (order is null) return NotFound();
        if (order.Status != OrderStatus.Renting)
        {
            TempData["Error"] = "Chỉ gửi email nhắc trả cho đơn đang thuê.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var today = VietnamClock.Today;
        var dueDate = order.EndDate.Date;
        bool sent;
        string noticeLabel;
        if (dueDate < today)
        {
            var lateDays = (today - dueDate).Days;
            sent = await _emailNotifyService.SendOverdueWarningAsync(order.User, order, _policy, lateDays, cancellationToken);
            noticeLabel = $"cảnh báo quá hạn {lateDays} ngày";
        }
        else if (dueDate == today)
        {
            sent = await _emailNotifyService.SendDueTodayWarningAsync(order.User, order, _policy, cancellationToken);
            noticeLabel = "cảnh báo đến hạn trả hôm nay";
        }
        else
        {
            sent = await _emailNotifyService.SendReturnReminderAsync(order.User, order, _policy, cancellationToken);
            noticeLabel = "nhắc lịch trả thiết bị";
        }

        if (sent)
        {
            order.ReturnReminderSentAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            TempData["Success"] = $"Đã gửi email {noticeLabel} kèm bảng phí trễ hạn tới {order.User.Email}.";
        }
        else
        {
            TempData["Error"] = "Chưa gửi được email. Hãy kiểm tra cấu hình SMTP và địa chỉ email khách hàng.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("giao-dich/{paymentId:int}/tat-toan"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Settle(int paymentId, int orderId, CancellationToken cancellationToken)
    {
        var resolvedOrderId = await _db.PaymentTransactions.AsNoTracking()
            .Where(item => item.Id == paymentId)
            .Select(item => (int?)item.RentalOrderId)
            .SingleOrDefaultAsync(cancellationToken) ?? orderId;
        try
        {
            var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            await _refundService.SettleAsync(paymentId, staffId, cancellationToken);
            TempData["Success"] = "Đã ghi nhận hoàn cọc/phí phạt. Trạng thái đơn được cập nhật.";
        }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id = resolvedOrderId });
    }

    [HttpPost("{id:int}/hoan-coc"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordDepositRefund(int id, CancellationToken cancellationToken)
    {
        try
        {
            var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            await _refundService.RecordDepositRefundAsync(id, staffId, cancellationToken);
            TempData["Success"] = "Đã ghi nhận hoàn cọc cho đơn thuê.";
        }
        catch (InvalidOperationException exception) { TempData["Error"] = exception.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:int}/hoan-tat"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteSettlement(int id, CancellationToken cancellationToken)
    {
        var order = await _db.RentalOrders.Include(item => item.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (order is null) return NotFound();
        if (order.Status != OrderStatus.Returned)
        {
            TempData["Error"] = "Chỉ hoàn tất quyết toán cho đơn đang ở trạng thái Chờ quyết toán (Returned).";
            return RedirectToAction(nameof(Details), new { id });
        }

        var hasPendingSettlement = order.PaymentTransactions.Any(p =>
            (p.Type == PaymentType.Refund || p.Type == PaymentType.Penalty) && p.Status == PaymentStatus.Pending);
        if (hasPendingSettlement)
        {
            TempData["Error"] = "Đơn vẫn còn giao dịch hoàn cọc hoặc phí phạt chưa xác nhận.";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Status = OrderStatus.Completed;
        await _db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã hoàn tất quyết toán và chuyển đơn sang trạng thái Completed.";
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
