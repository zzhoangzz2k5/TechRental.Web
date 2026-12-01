namespace TechRental.Web.Modules.Operations;

public sealed class HandoverDocumentLineViewModel
{
    public string ProductName { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public string Accessories { get; init; } = string.Empty;
    public decimal UnitPricePerDay { get; init; }
    public decimal LineTotal { get; init; }
    public int RentalDays { get; init; }
}


