using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Domain;

namespace TechRental.Web.Modules.Operations;

public sealed class ReturnReminderBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReturnReminderBackgroundService> _logger;

    public ReturnReminderBackgroundService(IServiceScopeFactory scopeFactory, ILogger<ReturnReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try { await SendUpcomingReturnRemindersAsync(stoppingToken); }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Return reminder cycle failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SendUpcomingReturnRemindersAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var emailService = scope.ServiceProvider.GetRequiredService<EmailNotifyService>();
        var tomorrow = VietnamClock.Today.AddDays(1);
        var dayAfterTomorrow = tomorrow.AddDays(1);
        var dueOrders = await db.RentalOrders
            .Where(order => order.Status == OrderStatus.Renting && order.EndDate >= tomorrow && order.EndDate < dayAfterTomorrow && order.ReturnReminderSentAtUtc == null)
            .Include(order => order.User)
            .ToListAsync(cancellationToken);

        foreach (var order in dueOrders)
        {
            if (await emailService.SendReturnReminderAsync(order.User, order, cancellationToken))
            {
                order.ReturnReminderSentAtUtc = DateTime.UtcNow;
            }
        }
        if (dueOrders.Any(order => order.ReturnReminderSentAtUtc.HasValue))
            await db.SaveChangesAsync(cancellationToken);
    }
}
