namespace TechRental.Web.Modules.Booking;

public sealed class CartLineViewModel
{
    public int ProductId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public decimal RentalPricePerDay { get; init; }
    public decimal DepositAmount { get; init; }
    public int Quantity { get; init; }
    public int AvailableQuantity { get; init; }
}
