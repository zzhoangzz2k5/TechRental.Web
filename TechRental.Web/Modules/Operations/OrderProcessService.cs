using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Operations;

public sealed class OrderProcessService
{
    private readonly ApplicationDbContext _db;

    public OrderProcessService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<PagedViewModel<RentalOrder>> GetOrdersAsync(OrderStatus? status, int page = 1, CancellationToken cancellationToken = default, string? searchText = null, bool overdueOnly = false)
    {
        page = Math.Max(1, page);
        const int pageSize = 20;
        var query = _db.RentalOrders.AsNoTracking().Include(order => order.User).Include(order => order.Details).ThenInclude(detail => detail.Product).AsQueryable();
        if (overdueOnly)
        {
            var today = VietnamClock.Today;
            query = query.Where(order => order.Status == OrderStatus.Renting && order.EndDate < today);
        }
        else if (status.HasValue)
        {
            query = query.Where(order => order.Status == status.Value);
        }
        var search = searchText?.Trim();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(order => order.OrderCode.Contains(search)
                || order.User.FullName.Contains(search)
                || (order.User.Email != null && order.User.Email.Contains(search))
                || (order.User.PhoneNumber != null && order.User.PhoneNumber.Contains(search))
                || (order.User.IdentityCardNumber != null && order.User.IdentityCardNumber.Contains(search)));
        }
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(order => order.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedViewModel<RentalOrder> { Items = items, CurrentPage = page, TotalCount = count, TotalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize)) };
    }

    public Task<RentalOrder?> GetOrderAsync(int orderId, CancellationToken cancellationToken = default) =>
        _db.RentalOrders.Include(order => order.User)
            .Include(order => order.Details).ThenInclude(detail => detail.Product)
            .Include(order => order.Details).ThenInclude(detail => detail.AccessoryChecklists)
            .Include(order => order.PaymentTransactions)
            .Include(order => order.ExtensionRequests)
            .SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken);

    public async Task ConfirmAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _db.RentalOrders.Include(item => item.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == orderId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy đơn thuê.");
        if (order.Status != OrderStatus.Pending) throw new InvalidOperationException("Đơn không còn ở trạng thái chờ xác nhận.");
        if (order.EndDate.Date < VietnamClock.Today) throw new InvalidOperationException("Đơn thuê đã quá ngày trả; không thể xác nhận.");
        if (!order.PaymentTransactions.Any(payment => payment.Type == PaymentType.RentalAndDeposit && payment.Status == PaymentStatus.Succeeded))
            throw new InvalidOperationException("Ghi nhận khoản thanh toán ban đầu trước khi xác nhận đơn.");
        order.Status = OrderStatus.Confirmed;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
