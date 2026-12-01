namespace TechRental.Web.Modules.Catalog;

public sealed class ProductCardViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public decimal RentalPricePerDay { get; init; }
    public decimal DepositAmount { get; init; }
    public double Rating { get; init; }
    public int ReviewCount { get; init; }
}
