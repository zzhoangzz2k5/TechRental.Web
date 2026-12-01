namespace TechRental.Web.Modules.Operations;

public sealed class ChecklistRowViewModel
{
    public int ChecklistId { get; set; }
    public string AccessoryName { get; set; } = string.Empty;
    public int ExpectedQuantity { get; set; }
    public int Quantity { get; set; }
    public decimal DamageFee { get; set; }
    public string? ConditionNote { get; set; }
}
