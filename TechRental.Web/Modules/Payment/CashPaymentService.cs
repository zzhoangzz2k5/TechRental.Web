using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Payment;

public sealed class CashPaymentService
{
    private readonly ApplicationDbContext _db;
    public CashPaymentService(ApplicationDbContext db) => _db = db;

    public async Task RecordAtCounterAsync(int paymentId, string staffId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(staffId)) throw new InvalidOperationException("Không xác định được nhân viên đang ghi nhận giao dịch.");
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .SingleOrDefaultAsync(item => item.Id == paymentId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy giao dịch cần ghi nhận.");
        if (payment.Type is PaymentType.Refund or PaymentType.Penalty) throw new InvalidOperationException("Khoản hoàn cọc hoặc phí phạt phải được quyết toán qua quy trình nhận trả.");
        if (payment.Status == PaymentStatus.Succeeded) throw new InvalidOperationException("Giao dịch đã được ghi nhận.");
        if (payment.Method is PaymentMethod.VNPay or PaymentMethod.MoMo or PaymentMethod.Visa && payment.Type != PaymentType.Extension)
            throw new InvalidOperationException("Giao dịch qua cổng thanh toán chỉ được xác nhận qua callback có chữ ký hợp lệ.");
        if (payment.Status != PaymentStatus.Pending && !(payment.Type == PaymentType.Extension && payment.Status == PaymentStatus.Failed))
            throw new InvalidOperationException("Giao dịch đã được ghi nhận hoặc đã kết thúc.");
        if (payment.Type == PaymentType.RentalAndDeposit && payment.RentalOrder.Status != OrderStatus.Pending)
            throw new InvalidOperationException("Khoản thanh toán ban đầu chỉ được ghi nhận khi đơn đang chờ xác nhận.");
        if (payment.Type == PaymentType.RemainingBalance && payment.RentalOrder.Status != OrderStatus.Confirmed)
            throw new InvalidOperationException("Chỉ thu phần tiền còn lại sau khi đơn đã được xác nhận.");
        if (payment.Type == PaymentType.Extension && payment.RentalOrder.Status != OrderStatus.Renting)
            throw new InvalidOperationException("Chỉ ghi nhận phí gia hạn khi đơn đang ở trạng thái thuê.");
        if (payment.Type is not (PaymentType.RentalAndDeposit or PaymentType.RemainingBalance or PaymentType.Extension))
            throw new InvalidOperationException("Loại giao dịch này không được ghi nhận theo quy trình thu tiền tại quầy.");

        var channel = payment.Method == PaymentMethod.VietQR ? "VIETQR-RECONCILED" : "CASH-COUNTER";
        if (payment.Type == PaymentType.Extension && payment.Method is PaymentMethod.VNPay or PaymentMethod.MoMo or PaymentMethod.Visa)
            payment.Method = PaymentMethod.Cash;
        payment.Status = PaymentStatus.Succeeded;
        payment.CompletedAtUtc = DateTime.UtcNow;
        payment.ProviderTransactionCode = $"{channel}:{staffId}";
        await _db.SaveChangesAsync(cancellationToken);
    }
}


