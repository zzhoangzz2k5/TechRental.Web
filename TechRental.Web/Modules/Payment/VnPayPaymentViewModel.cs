using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Payment;

public sealed class VnPayPaymentViewModel
{
    public int OrderId { get; init; }
    public int PaymentId { get; init; }
    public string OrderCode { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; }
    public PaymentType Type { get; init; }
    public string GatewayUrl { get; init; } = string.Empty;
    public DateTime? PaymentDeadlineUtc { get; init; }
}
