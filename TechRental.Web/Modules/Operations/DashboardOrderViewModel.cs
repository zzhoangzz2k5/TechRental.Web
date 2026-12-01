namespace TechRental.Web.Modules.Operations;

public sealed class DashboardOrderViewModel
{
    public int Id { get; init; }
    public string OrderCode { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public DateTime EndDate { get; init; }
    public int DaysOverdue { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; }
}
