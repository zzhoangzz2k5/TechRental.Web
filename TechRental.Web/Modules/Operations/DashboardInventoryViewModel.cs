namespace TechRental.Web.Modules.Operations;

public sealed class DashboardInventoryViewModel
{
    public int ProductId { get; init; }
    public string Name { get; init; } = string.Empty;
    public int ReadyQuantity { get; init; }
    public int MaintenanceQuantity { get; init; }
}
