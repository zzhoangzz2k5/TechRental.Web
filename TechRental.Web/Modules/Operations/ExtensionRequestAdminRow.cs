using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Operations;

public sealed class ExtensionRequestAdminRow
{
    public RentalExtensionRequest Request { get; init; } = null!;
    public PaymentTransaction? Payment { get; init; }
}
