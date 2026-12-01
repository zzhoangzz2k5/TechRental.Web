using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Domain;

namespace TechRental.Web.Modules.Operations;

public sealed class DashboardService
{
    private readonly ApplicationDbContext _db;

    public DashboardService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<AdminDashboardViewModel> GetAsync(CancellationToken cancellationToken = default)
    {
        var today = VietnamClock.Today;
        var monthStart = VietnamClock.ToUtc(new DateTime(today.Year, today.Month, 1));
        var overdue = await _db.RentalOrders.AsNoTracking()
            .Where(order => order.Status == OrderStatus.Renting && order.EndDate < today)
            .OrderBy(order => order.EndDate)
            .Select(order => new DashboardOrderViewModel
            {
                Id = order.Id,
                OrderCode = order.OrderCode,
                CustomerName = order.User.FullName,
                EndDate = order.EndDate,
                DaysOverdue = (today - order.EndDate).Days,
                Status = order.Status.ToString(),
                CreatedAtUtc = order.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var recentOrders = await _db.RentalOrders.AsNoTracking()
            .OrderByDescending(order => order.CreatedAtUtc)
            .Take(8)
            .Select(order => new DashboardOrderViewModel
            {
                Id = order.Id,
                OrderCode = order.OrderCode,
                CustomerName = order.User.FullName,
                EndDate = order.EndDate,
                Status = order.Status.ToString(),
                CreatedAtUtc = order.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var lowStockProducts = await _db.Products.AsNoTracking()
            .Where(product => product.IsActive && product.TotalQuantity - product.MaintenanceQuantity <= 1)
            .OrderBy(product => product.TotalQuantity - product.MaintenanceQuantity)
            .ThenBy(product => product.Name)
            .Take(8)
            .Select(product => new DashboardInventoryViewModel
            {
                ProductId = product.Id,
                Name = product.Name,
                ReadyQuantity = product.TotalQuantity - product.MaintenanceQuantity,
                MaintenanceQuantity = product.MaintenanceQuantity
            })
            .ToListAsync(cancellationToken);

        var topProductRows = await _db.RentalOrderDetails.AsNoTracking()
            .Where(detail => detail.RentalOrder.Status != OrderStatus.Cancelled && detail.RentalOrder.Status != OrderStatus.Pending)
            .GroupBy(detail => new { detail.ProductId, detail.Product.Name })
            .Select(group => new { group.Key.Name, RentedQuantity = group.Sum(detail => detail.Quantity) })
            .OrderByDescending(row => row.RentedQuantity)
            .Take(5)
            .ToListAsync(cancellationToken);

        var transactions = await _db.PaymentTransactions.AsNoTracking()
            .Where(payment => payment.Status == PaymentStatus.Succeeded && payment.CompletedAtUtc >= monthStart)
            .Select(payment => new
            {
                payment.Amount,
                payment.Type,
                payment.RentalOrder.DepositAmount,
                payment.RentalOrder.DepositOption
            })
            .ToListAsync(cancellationToken);

        var revenueThisMonth = transactions
            .Where(payment => payment.Type != PaymentType.Refund)
            .Sum(payment => payment.Type == PaymentType.RentalAndDeposit && payment.DepositOption == DepositOption.FullMoneyDeposit
                ? Math.Max(0m, payment.Amount - payment.DepositAmount)
                : payment.Amount);

        return new AdminDashboardViewModel
        {
            TotalOrders = await _db.RentalOrders.CountAsync(cancellationToken),
            PendingOrders = await _db.RentalOrders.CountAsync(order => order.Status == OrderStatus.Pending, cancellationToken),
            ActiveRentals = await _db.RentalOrders.CountAsync(order => order.Status == OrderStatus.Renting, cancellationToken),
            OverdueCount = overdue.Count,
            RevenueThisMonth = revenueThisMonth,
            RefundsThisMonth = transactions.Where(payment => payment.Type == PaymentType.Refund).Sum(payment => payment.Amount),
            TopProducts = topProductRows.Select(row => new DashboardProductViewModel { Name = row.Name, RentedQuantity = row.RentedQuantity }).ToList(),
            OverdueOrders = overdue,
            RecentOrders = recentOrders,
            LowStockProducts = lowStockProducts
        };
    }
}
