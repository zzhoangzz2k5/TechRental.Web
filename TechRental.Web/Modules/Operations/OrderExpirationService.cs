using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Operations;

public sealed class OrderExpirationService
{
    public const string AutoExpiredTransactionCode = "AUTO-EXPIRED-UNPAID-1H";
    private readonly ApplicationDbContext _db;
    private readonly RentalPolicyOptions _policy;
    private readonly EmailNotifyService _emailNotifyService;
    private readonly ILogger<OrderExpirationService> _logger;

    public OrderExpirationService(
        ApplicationDbContext db,
        IOptions<RentalPolicyOptions> policyOptions,
        EmailNotifyService emailNotifyService,
        ILogger<OrderExpirationService> logger)
    {
        _db = db;
        _policy = policyOptions.Value;
        _emailNotifyService = emailNotifyService;
        _logger = logger;
    }

    public async Task<int> CancelExpiredOrdersAsync(CancellationToken cancellationToken = default)
    {
        var timeoutMinutes = _policy.EffectiveUnpaidOrderTimeoutMinutes;
        var cutoffUtc = DateTime.UtcNow.AddMinutes(-timeoutMinutes);

        var expiredOrders = await _db.RentalOrders
            .Include(order => order.User)
            .Include(order => order.PaymentTransactions)
            .Where(order => order.Status == OrderStatus.Pending
                && order.CreatedAtUtc <= cutoffUtc
                && !order.PaymentTransactions.Any(payment => payment.Type == PaymentType.RentalAndDeposit
                    && (payment.Status == PaymentStatus.Succeeded || payment.ProviderTransactionCode == "CUSTOMER-REPORTED-PAID")))
            .ToListAsync(cancellationToken);

        if (expiredOrders.Count == 0) return 0;

        foreach (var order in expiredOrders)
        {
            MarkOrderExpired(order);
        }

        await _db.SaveChangesAsync(cancellationToken);

        foreach (var order in expiredOrders)
        {
            await TryNotifyExpiredAsync(order, timeoutMinutes, cancellationToken);
        }

        return expiredOrders.Count;
    }

    public async Task<bool> ExpireIfNeededAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _db.RentalOrders
            .Include(item => item.User)
            .Include(item => item.PaymentTransactions)
            .SingleOrDefaultAsync(item => item.Id == orderId, cancellationToken);
        if (order is null || order.Status != OrderStatus.Pending || !_policy.IsPaymentExpired(order))
            return false;

        if (order.PaymentTransactions.Any(payment => payment.Type == PaymentType.RentalAndDeposit
            && (payment.Status == PaymentStatus.Succeeded || payment.ProviderTransactionCode == "CUSTOMER-REPORTED-PAID")))
            return false;

        MarkOrderExpired(order);
        await _db.SaveChangesAsync(cancellationToken);
        await TryNotifyExpiredAsync(order, _policy.EffectiveUnpaidOrderTimeoutMinutes, cancellationToken);
        return true;
    }

    private static void MarkOrderExpired(RentalOrder order)
    {
        order.Status = OrderStatus.Cancelled;
        var now = DateTime.UtcNow;
        foreach (var payment in order.PaymentTransactions.Where(item => item.Status == PaymentStatus.Pending && item.Type != PaymentType.Refund))
        {
            payment.Status = PaymentStatus.Failed;
            payment.ProviderTransactionCode ??= AutoExpiredTransactionCode;
            payment.CompletedAtUtc ??= now;
        }
    }

    private async Task TryNotifyExpiredAsync(RentalOrder order, int timeoutMinutes, CancellationToken cancellationToken)
    {
        try
        {
            await _emailNotifyService.SendOrderExpiredAsync(order.User, order, timeoutMinutes, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Failed to send auto-expiration email for order {OrderCode}.", order.OrderCode);
        }
    }
}
