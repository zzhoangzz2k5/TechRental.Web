using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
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
        var today = VietnamClock.Today;
        if (start < today || end < start || quantity < 1 || (end - start).Days > 89)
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

        var reservations = await _db.RentalOrderDetails.AsNoTracking()
            .Where(detail => detail.ProductId == productId
                && BlockingStatuses.Contains(detail.RentalOrder.Status)
                && (!excludedOrderId.HasValue || detail.RentalOrderId != excludedOrderId.Value)
                && detail.RentalOrder.StartDate <= end
                && (detail.RentalOrder.EndDate >= start
                    || (detail.RentalOrder.Status == OrderStatus.Renting && today >= start)))
            .Select(detail => new
            {
                detail.RentalOrder.StartDate,
                detail.RentalOrder.EndDate,
                detail.RentalOrder.Status,
                detail.Quantity
            })
            .ToListAsync(cancellationToken);

        var peakReserved = 0;
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            var reservedForDay = 0;
            foreach (var reservation in reservations)
            {
                var effectiveEnd = reservation.Status == OrderStatus.Renting && reservation.EndDate.Date < today
                    ? today
                    : reservation.EndDate.Date;
                if (reservation.StartDate.Date <= day && effectiveEnd >= day)
                    reservedForDay += reservation.Quantity;
            }
            if (reservedForDay > peakReserved) peakReserved = reservedForDay;
        }

        var available = Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity - peakReserved);
        return new AvailabilityQuote { ProductId = productId, RequestedQuantity = quantity, AvailableQuantity = available };
    }
}
