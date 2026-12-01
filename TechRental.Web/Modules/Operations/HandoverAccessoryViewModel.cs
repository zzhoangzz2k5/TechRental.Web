namespace TechRental.Web.Modules.Operations;

public sealed class HandoverAccessoryViewModel
{
    public string ProductName { get; init; } = string.Empty;
    public string ItemName { get; init; } = string.Empty;
    public int ExpectedQuantity { get; init; }
    public int HandedOverQuantity { get; init; }
    public int ReturnedQuantity { get; init; }
    public decimal DamageFee { get; init; }
    public string? ReturnConditionNote { get; init; }
}
