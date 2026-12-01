using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Domain;

namespace TechRental.Web.Modules.Operations;

public sealed class RefundService
{
    private readonly ApplicationDbContext _db;
    private readonly RentalPolicyOptions _policy;

    public RefundService(ApplicationDbContext db, IOptions<RentalPolicyOptions> policy)
    {
        _db = db;
        _policy = policy.Value;
    }

    public async Task CompleteHandoverAsync(int orderId, string staffId, IReadOnlyCollection<OrderChecklistInput> checklist, CancellationToken cancellationToken = default)
    {
        var order = await LoadOrderAsync(orderId, cancellationToken);
        if (order.Status != OrderStatus.Confirmed) throw new InvalidOperationException("Chỉ có thể bàn giao đơn đã xác nhận.");
        if (!order.PaymentTransactions.Any(payment => payment.Type == PaymentType.RentalAndDeposit && payment.Status == PaymentStatus.Succeeded))
            throw new InvalidOperationException("Chưa ghi nhận khoản thanh toán ban đầu cho đơn.");
        if (order.PaymentTransactions.Any(payment => payment.Type == PaymentType.RemainingBalance && payment.Status != PaymentStatus.Succeeded))
            throw new InvalidOperationException("Vui lòng thu đủ phần tiền thuê còn lại tại quầy trước khi bàn giao thiết bị.");

        var supplied = checklist.ToDictionary(item => item.ChecklistId);
        var expected = order.Details.SelectMany(detail => detail.AccessoryChecklists).ToList();
        if (supplied.Count != expected.Count || expected.Any(item => !supplied.ContainsKey(item.Id)))
            throw new InvalidOperationException("Vui lòng kiểm tra tất cả phụ kiện trong checklist bàn giao.");

        foreach (var line in expected)
        {
            var input = supplied[line.Id];
            if (input.Quantity != line.ExpectedQuantity)
                throw new InvalidOperationException($"Bàn giao đủ {line.ExpectedQuantity} × {line.AccessoryName} trước khi xác nhận.");
            line.HandedOverQuantity = input.Quantity;
        }

        order.Status = OrderStatus.Renting;
        order.HandedOverAtUtc = DateTime.UtcNow;
        order.HandoverStaffId = staffId;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(decimal LateFee, decimal DamageFee, decimal Refund, decimal ExtraPenalty)> RecordReturnAsync(
        int orderId, string staffId, IReadOnlyCollection<OrderChecklistInput> checklist, CancellationToken cancellationToken = default)
    {
        var order = await LoadOrderAsync(orderId, cancellationToken);
        if (order.Status != OrderStatus.Renting) throw new InvalidOperationException("Chỉ có thể nhận trả đơn đang thuê.");

        var unpaidExtension = order.PaymentTransactions.FirstOrDefault(payment => payment.Type == PaymentType.Extension
            && payment.Status is PaymentStatus.Pending or PaymentStatus.Failed);
        if (unpaidExtension is not null)
            throw new InvalidOperationException($"Đơn còn phí gia hạn {unpaidExtension.Amount:N0}đ chưa thanh toán. Hãy xác nhận thu khoản này trước khi nhận trả để không hoàn cọc nhầm.");

        var supplied = checklist.ToDictionary(item => item.ChecklistId);
        var expected = order.Details.SelectMany(detail => detail.AccessoryChecklists).ToList();
        if (supplied.Count != expected.Count || expected.Any(item => !supplied.ContainsKey(item.Id)))
            throw new InvalidOperationException("Vui lòng kiểm tra toàn bộ phụ kiện trước khi xác nhận trả.");

        decimal damageFee = 0;
        foreach (var line in expected)
        {
            var input = supplied[line.Id];
            if (input.Quantity < 0 || input.Quantity > line.HandedOverQuantity)
                throw new InvalidOperationException($"Số lượng trả của {line.AccessoryName} không hợp lệ.");
            if (input.DamageFee < 0) throw new InvalidOperationException("Phí hư hỏng không thể âm.");
            var missingQuantity = line.HandedOverQuantity - input.Quantity;
            var missingFee = missingQuantity * _policy.DefaultDamageFee;
            line.ReturnedQuantity = input.Quantity;
            line.DamageFee = input.DamageFee + missingFee;
            line.ReturnConditionNote = input.ConditionNote?.Trim();
            damageFee += line.DamageFee;
        }

        var today = VietnamClock.Today;
        var lateDays = Math.Max(0, (today - order.EndDate.Date).Days);
        var lateFee = lateDays * _policy.LateFeePerProductPerDay * order.Details.Sum(detail => detail.Quantity);
        var totalPenalty = lateFee + damageFee;
        var refundableDeposit = order.DepositAmount;
        var refundAmount = Math.Max(0, refundableDeposit - totalPenalty);
        var extraPenalty = Math.Max(0, totalPenalty - refundableDeposit);

        order.PenaltyAmount = totalPenalty;
        order.RefundAmount = refundAmount;
        order.ReturnedAtUtc = DateTime.UtcNow;
        order.ReturnStaffId = staffId;
        order.Status = OrderStatus.Returned;

        var originalMethod = order.PaymentTransactions
            .Where(payment => payment.Type == PaymentType.RentalAndDeposit && payment.Status == PaymentStatus.Succeeded)
            .Select(payment => (PaymentMethod?)payment.Method)
            .FirstOrDefault() ?? PaymentMethod.Cash;

        if (refundAmount > 0)
        {
            order.PaymentTransactions.Add(new PaymentTransaction
            {
                Amount = refundAmount,
                Method = originalMethod,
                Type = PaymentType.Refund,
                Status = PaymentStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });
        }
        if (extraPenalty > 0)
        {
            order.PaymentTransactions.Add(new PaymentTransaction
            {
                Amount = extraPenalty,
                Method = PaymentMethod.Cash,
                Type = PaymentType.Penalty,
                Status = PaymentStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        if (refundAmount == 0 && extraPenalty == 0)
            order.Status = OrderStatus.Completed;

        await _db.SaveChangesAsync(cancellationToken);
        return (lateFee, damageFee, refundAmount, extraPenalty);
    }

    public async Task SettleAsync(int paymentTransactionId, CancellationToken cancellationToken = default)
    {
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .SingleOrDefaultAsync(item => item.Id == paymentTransactionId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy giao dịch.");
        if (payment.Type is not (PaymentType.Refund or PaymentType.Penalty))
            throw new InvalidOperationException("Giao dịch này không phải khoản hoàn cọc hoặc phí phạt.");
        if (payment.Status != PaymentStatus.Pending) throw new InvalidOperationException("Giao dịch đã được xử lý.");

        payment.Status = PaymentStatus.Succeeded;
        payment.CompletedAtUtc = DateTime.UtcNow;
        if (payment.Type == PaymentType.Refund)
            payment.ProviderTransactionCode ??= $"MANUAL-{DateTime.UtcNow:yyyyMMddHHmmss}";

        if (payment.RentalOrder.Status == OrderStatus.Returned)
        {
            var unsettled = await _db.PaymentTransactions.AnyAsync(item => item.RentalOrderId == payment.RentalOrderId
                && (item.Type == PaymentType.Refund || item.Type == PaymentType.Penalty)
                && item.Status == PaymentStatus.Pending, cancellationToken);
            if (!unsettled) payment.RentalOrder.Status = OrderStatus.Completed;
        }
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordDepositRefundAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _db.RentalOrders.Include(item => item.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == orderId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy đơn thuê.");
        if (order.Status is not (OrderStatus.Returned or OrderStatus.Cancelled))
            throw new InvalidOperationException("Chỉ ghi nhận hoàn tiền sau khi đơn đã nhận trả hoặc bị hủy.");
        if (order.RefundAmount <= 0)
            throw new InvalidOperationException("Đơn này không có khoản tiền cọc cần hoàn.");
        if (order.PaymentTransactions.Any(item => item.Type == PaymentType.Refund && item.Status == PaymentStatus.Succeeded))
            throw new InvalidOperationException("Khoản hoàn cọc của đơn này đã được ghi nhận.");

        var refund = order.PaymentTransactions.FirstOrDefault(item => item.Type == PaymentType.Refund && item.Status == PaymentStatus.Pending);
        if (refund is null)
        {
            var originalMethod = order.PaymentTransactions
                .Where(item => item.Type == PaymentType.RentalAndDeposit && item.Status == PaymentStatus.Succeeded)
                .Select(item => (PaymentMethod?)item.Method).FirstOrDefault() ?? PaymentMethod.Cash;
            refund = new PaymentTransaction
            {
                RentalOrderId = order.Id, Amount = order.RefundAmount, Method = originalMethod,
                Type = PaymentType.Refund, Status = PaymentStatus.Pending, CreatedAtUtc = DateTime.UtcNow
            };
            _db.PaymentTransactions.Add(refund);
        }

        refund.Status = PaymentStatus.Succeeded;
        refund.CompletedAtUtc = DateTime.UtcNow;
        refund.ProviderTransactionCode ??= $"MANUAL-{DateTime.UtcNow:yyyyMMddHHmmss}";
        var unsettled = order.PaymentTransactions.Any(item => (item.Type == PaymentType.Refund || item.Type == PaymentType.Penalty)
            && item.Status == PaymentStatus.Pending && item.Id != refund.Id);
        if (!unsettled && order.Status == OrderStatus.Returned) order.Status = OrderStatus.Completed;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<RentalOrder> LoadOrderAsync(int orderId, CancellationToken cancellationToken) =>
        await _db.RentalOrders.Include(order => order.Details).ThenInclude(detail => detail.AccessoryChecklists)
            .Include(order => order.PaymentTransactions)
            .SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken)
        ?? throw new InvalidOperationException("Không tìm thấy đơn thuê.");
}
