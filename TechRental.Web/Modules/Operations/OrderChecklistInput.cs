namespace TechRental.Web.Modules.Operations;

public sealed class OrderChecklistInput
{
    public int ChecklistId { get; set; }
    public int Quantity { get; set; }
    public decimal DamageFee { get; set; }
    public string? ConditionNote { get; set; }
}
