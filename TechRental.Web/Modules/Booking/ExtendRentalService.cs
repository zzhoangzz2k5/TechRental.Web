using System.Data;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Booking;

public sealed class ExtendRentalService
{
    private readonly ApplicationDbContext _db;
    private readonly AvailabilityService _availabilityService;

    public ExtendRentalService(ApplicationDbContext db, AvailabilityService availabilityService)
    {
        _db = db;
        _availabilityService = availabilityService;
    }

    public async Task<RentalExtensionRequest> RequestAsync(string userId, int orderId, DateTime requestedEndDate, CancellationToken cancellationToken = default)
    {
        var order = await _db.RentalOrders.Include(item => item.Details).ThenInclude(detail => detail.Product)
            .SingleOrDefaultAsync(item => item.Id == orderId && item.UserId == userId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy đơn thuê của bạn.");
        if (order.Status != OrderStatus.Renting) throw new InvalidOperationException("Chỉ đơn đang thuê mới được yêu cầu gia hạn.");
        var today = VietnamClock.Today;
        if (order.EndDate.Date < today) throw new InvalidOperationException("Đơn đã quá hạn trả; vui lòng liên hệ cửa hàng để làm thủ tục nhận trả.");
        if (requestedEndDate.Date <= order.EndDate.Date || requestedEndDate.Date < today)
            throw new InvalidOperationException("Ngày trả mới phải sau hạn trả hiện tại và từ hôm nay trở đi.");
        if ((requestedEndDate.Date - order.EndDate.Date).Days > 30) throw new InvalidOperationException("Mỗi yêu cầu chỉ được gia hạn tối đa 30 ngày.");

        var hasPending = await _db.RentalExtensionRequests.AnyAsync(request => request.RentalOrderId == orderId && request.Status == ExtensionRequestStatus.Pending, cancellationToken);
        if (hasPending) throw new InvalidOperationException("Đơn này đã có yêu cầu gia hạn đang chờ cửa hàng xử lý.");

        var extensionStart = order.EndDate.Date.AddDays(1);
        foreach (var detail in order.Details)
        {
            var availability = await _availabilityService.CheckAsync(detail.ProductId, detail.Quantity, extensionStart, requestedEndDate.Date, cancellationToken, excludedOrderId: order.Id);
            if (!availability.IsAvailable)
                throw new InvalidOperationException($"Lịch kế tiếp của {detail.Product.Name} đã có người đặt; không thể gia hạn thời gian này.");
        }

        var extensionDays = (requestedEndDate.Date - order.EndDate.Date).Days;
        var amount = order.Details.Sum(detail => detail.UnitPricePerDay * detail.Quantity * extensionDays);
        var request = new RentalExtensionRequest
        {
            RentalOrderId = order.Id,
            RequestedEndDate = requestedEndDate.Date,
            QuotedAmount = amount,
            Status = ExtensionRequestStatus.Pending,
            RequestedAtUtc = DateTime.UtcNow
        };
        _db.RentalExtensionRequests.Add(request);
        await _db.SaveChangesAsync(cancellationToken);
        return request;
    }

    public async Task DecideAsync(int requestId, bool approve, string? staffNote, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var request = await _db.RentalExtensionRequests
            .Include(item => item.RentalOrder).ThenInclude(order => order.Details)
            .SingleOrDefaultAsync(item => item.Id == requestId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy yêu cầu gia hạn.");
        if (request.Status != ExtensionRequestStatus.Pending) throw new InvalidOperationException("Yêu cầu gia hạn đã được xử lý.");

        var normalizedNote = staffNote?.Trim();
        if (normalizedNote is { Length: > 500 })
            throw new InvalidOperationException("Ghi chú nhân viên tối đa 500 ký tự.");

        if (approve)
        {
            if (request.RentalOrder.Status != OrderStatus.Renting) throw new InvalidOperationException("Đơn thuê không còn ở trạng thái đang thuê.");
            if (request.RequestedEndDate.Date <= request.RentalOrder.EndDate.Date)
                throw new InvalidOperationException("Ngày gia hạn yêu cầu không còn lớn hơn hạn trả hiện tại.");
            var extensionStart = request.RentalOrder.EndDate.Date.AddDays(1);
            foreach (var detail in request.RentalOrder.Details)
            {
                var availability = await _availabilityService.CheckAsync(detail.ProductId, detail.Quantity, extensionStart, request.RequestedEndDate, cancellationToken, excludedOrderId: request.RentalOrderId);
                if (!availability.IsAvailable) throw new InvalidOperationException("Lịch vừa thay đổi và không còn đủ số lượng để duyệt gia hạn.");
            }

            request.RentalOrder.EndDate = request.RequestedEndDate;
            request.RentalOrder.RentalSubtotal += request.QuotedAmount;
            request.RentalOrder.TotalAmount += request.QuotedAmount;
            request.RentalOrder.ReturnReminderSentAtUtc = null;
            request.RentalOrder.PaymentTransactions.Add(new PaymentTransaction
            {
                Amount = request.QuotedAmount,
                Method = PaymentMethod.Cash,
                Type = PaymentType.Extension,
                Status = PaymentStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });
            request.Status = ExtensionRequestStatus.Approved;
        }
        else
        {
            request.Status = ExtensionRequestStatus.Rejected;
        }

        request.StaffNote = normalizedNote;
        request.DecidedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
