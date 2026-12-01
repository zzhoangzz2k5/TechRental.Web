namespace TechRental.Web.Modules.Booking;

public sealed class AvailabilityQuote
{
    public int ProductId { get; init; }
    public int RequestedQuantity { get; init; }
    public int AvailableQuantity { get; init; }
    public bool IsAvailable => RequestedQuantity > 0 && AvailableQuantity >= RequestedQuantity;
}
