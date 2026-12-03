using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Modules.Operations;

namespace TechRental.Web.Modules.Payment;

public sealed class CashPaymentService
{
    private readonly ApplicationDbContext _db;
    private readonly RentalPolicyOptions _policy;

    public CashPaymentService(ApplicationDbContext db, IOptions<RentalPolicyOptions> policyOptions)
    {
        _db = db;
        _policy = policyOptions.Value;
    }

    public async Task RecordAtCounterAsync(int paymentId, string staffId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(staffId)) throw new InvalidOperationException("Không xác định được nhân viên đang ghi nhận giao dịch.");
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder).ThenInclude(order => order.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == paymentId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy giao dịch cần ghi nhận.");
        if (payment.Type is PaymentType.Refund or PaymentType.Penalty) throw new InvalidOperationException("Khoản hoàn cọc hoặc phí phạt phải được quyết toán qua quy trình nhận trả.");
        if (payment.Status == PaymentStatus.Succeeded) throw new InvalidOperationException("Giao dịch đã được ghi nhận.");
        if (payment.Type == PaymentType.RentalAndDeposit
            && payment.RentalOrder.PaymentTransactions.Any(other => other.Type == PaymentType.RentalAndDeposit && other.Status == PaymentStatus.Succeeded))
        {
            throw new InvalidOperationException("Khoản thanh toán ban đầu của đơn này đã được ghi nhận.");
        }

        var canConfirmFailedAttempt = payment.Status == PaymentStatus.Failed
            && payment.Type is PaymentType.RentalAndDeposit or PaymentType.Extension
            && !payment.RentalOrder.PaymentTransactions.Any(newer => newer.Type == payment.Type && newer.Id > payment.Id);
        if (payment.Status != PaymentStatus.Pending && !canConfirmFailedAttempt)
            throw new InvalidOperationException("Giao dịch đã được ghi nhận hoặc đã có lần thanh toán mới hơn.");
        if (payment.Type == PaymentType.RentalAndDeposit && payment.RentalOrder.Status == OrderStatus.Pending && _policy.IsPaymentExpired(payment.RentalOrder))
        {
            payment.RentalOrder.Status = OrderStatus.Cancelled;
            var now = DateTime.UtcNow;
            foreach (var pending in payment.RentalOrder.PaymentTransactions.Where(item => item.Status == PaymentStatus.Pending && item.Type != PaymentType.Refund))
            {
                pending.Status = PaymentStatus.Failed;
                pending.ProviderTransactionCode ??= OrderExpirationService.AutoExpiredTransactionCode;
                pending.CompletedAtUtc ??= now;
            }
            await _db.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException($"Đơn thuê đã quá thời hạn thanh toán {_policy.EffectiveUnpaidOrderTimeoutMinutes} phút và đã được tự động hủy.");
        }
        if (payment.Type == PaymentType.RentalAndDeposit && payment.RentalOrder.Status != OrderStatus.Pending)
            throw new InvalidOperationException("Khoản thanh toán ban đầu chỉ được ghi nhận khi đơn đang chờ xác nhận.");
        if (payment.Type == PaymentType.RemainingBalance && payment.RentalOrder.Status != OrderStatus.Confirmed)
            throw new InvalidOperationException("Chỉ thu phần tiền còn lại sau khi đơn đã được xác nhận.");
        if (payment.Type == PaymentType.Extension && payment.RentalOrder.Status != OrderStatus.Renting)
            throw new InvalidOperationException("Chỉ ghi nhận phí gia hạn khi đơn đang ở trạng thái thuê.");
        if (payment.Type is not (PaymentType.RentalAndDeposit or PaymentType.RemainingBalance or PaymentType.Extension))
            throw new InvalidOperationException("Loại giao dịch này không được ghi nhận theo quy trình thu tiền tại quầy.");

        var channel = payment.Method switch
        {
            PaymentMethod.VietQR => "VIETQR-RECONCILED",
            PaymentMethod.VNPay => "VNPAY-STAFF-CONFIRMED",
            PaymentMethod.Visa => "VISA-STAFF-CONFIRMED",
            _ => "CASH-COUNTER"
        };
        payment.Status = PaymentStatus.Succeeded;
        payment.CompletedAtUtc = DateTime.UtcNow;
        payment.ProviderTransactionCode = $"{channel}:{staffId}";
        await _db.SaveChangesAsync(cancellationToken);
    }
}


