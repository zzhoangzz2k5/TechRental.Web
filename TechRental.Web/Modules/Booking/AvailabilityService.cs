using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Booking;

public sealed class AvailabilityService
{
    private static readonly OrderStatus[] BlockingStatuses = [OrderStatus.Pending, OrderStatus.Confirmed, OrderStatus.Renting];
    private readonly ApplicationDbContext _db;

    public AvailabilityService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<AvailabilityQuote> CheckAsync(int productId, int quantity, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default, int? excludedOrderId = null)
    {
        var start = startDate.Date;
        var end = endDate.Date;
        if (end < start || quantity < 1)
        {
            return new AvailabilityQuote { ProductId = productId, RequestedQuantity = quantity, AvailableQuantity = 0 };
        }

        var product = await _db.Products.AsNoTracking()
            .Where(item => item.Id == productId && item.IsActive)
            .Select(item => new { item.TotalQuantity, item.MaintenanceQuantity })
            .SingleOrDefaultAsync(cancellationToken);
        if (product is null)
        {
            return new AvailabilityQuote { ProductId = productId, RequestedQuantity = quantity, AvailableQuantity = 0 };
        }

        var reservedQuantity = await _db.RentalOrderDetails
            .Where(detail => detail.ProductId == productId
                && BlockingStatuses.Contains(detail.RentalOrder.Status)
                && (!excludedOrderId.HasValue || detail.RentalOrderId != excludedOrderId.Value)
                && detail.RentalOrder.StartDate <= end
                && detail.RentalOrder.EndDate >= start)
            .SumAsync(detail => (int?)detail.Quantity, cancellationToken) ?? 0;

        var available = Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity - reservedQuantity);
        return new AvailabilityQuote { ProductId = productId, RequestedQuantity = quantity, AvailableQuantity = available };
    }
}
