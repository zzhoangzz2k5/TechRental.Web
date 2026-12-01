namespace TechRental.Web.Modules.Booking;

public sealed class PricingLine
{
    public int ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal UnitPricePerDay { get; init; }
    public int RentalDays { get; init; }
    public decimal LineTotal { get; init; }
}
