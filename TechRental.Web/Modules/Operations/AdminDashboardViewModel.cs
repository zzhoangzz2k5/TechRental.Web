namespace TechRental.Web.Modules.Operations;

public sealed class AdminDashboardViewModel
{
    public int TotalOrders { get; init; }
    public int PendingOrders { get; init; }
    public int ActiveRentals { get; init; }
    public int OverdueCount { get; init; }
    public decimal RevenueThisMonth { get; init; }
    public decimal RefundsThisMonth { get; init; }
    public IReadOnlyList<DashboardProductViewModel> TopProducts { get; init; } = [];
    public IReadOnlyList<DashboardOrderViewModel> OverdueOrders { get; init; } = [];
    public IReadOnlyList<DashboardOrderViewModel> RecentOrders { get; init; } = [];
    public IReadOnlyList<DashboardInventoryViewModel> LowStockProducts { get; init; } = [];
}
