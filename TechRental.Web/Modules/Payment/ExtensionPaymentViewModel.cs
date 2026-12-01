using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Payment;

public sealed class ExtensionPaymentViewModel
{
    public PaymentTransaction Payment { get; init; } = null!;
}
