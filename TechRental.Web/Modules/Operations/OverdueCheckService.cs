using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Domain;

namespace TechRental.Web.Modules.Operations;

public sealed class OverdueCheckService
{
    private readonly ApplicationDbContext _db;
    public OverdueCheckService(ApplicationDbContext db) => _db = db;

    public Task<int> CountAsync(DateTime? date = null, CancellationToken cancellationToken = default)
    {
        var today = (date ?? VietnamClock.Today).Date;
        return _db.RentalOrders.CountAsync(order => order.Status == OrderStatus.Renting && order.EndDate < today, cancellationToken);
    }
}
