namespace TechRental.Web.Modules.Payment;

public sealed class CashPaymentViewModel
{
    public int OrderId { get; init; }
    public int? PaymentId { get; init; }
    public string OrderCode { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public TechRental.Web.Domain.Enums.PaymentType Type { get; init; }
    public DateTime? PaymentDeadlineUtc { get; init; }
}
