using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Domain.Entities;

public class PaymentTransaction
{
    public int Id { get; set; }
    public int RentalOrderId { get; set; }
    public RentalOrder RentalOrder { get; set; } = null!;
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentType Type { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? ProviderTransactionCode { get; set; }
    public string? MerchantReference { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}
