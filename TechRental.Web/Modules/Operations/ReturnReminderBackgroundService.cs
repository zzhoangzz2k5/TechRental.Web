using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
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
        var policy = scope.ServiceProvider.GetRequiredService<IOptions<RentalPolicyOptions>>().Value;
        var today = VietnamClock.Today;
        var tomorrow = today.AddDays(1);
        var dueOrders = await db.RentalOrders
            .Where(order => order.Status == OrderStatus.Renting && order.EndDate <= tomorrow)
            .Include(order => order.User)
            .Include(order => order.Details).ThenInclude(detail => detail.Product)
            .ToListAsync(cancellationToken);

        foreach (var order in dueOrders)
        {
            var lastSentDate = order.ReturnReminderSentAtUtc.HasValue
                ? VietnamClock.FromUtc(order.ReturnReminderSentAtUtc.Value).Date
                : (DateTime?)null;
            if (lastSentDate.HasValue && lastSentDate.Value >= today) continue;

            var dueDate = order.EndDate.Date;
            bool sent;
            if (dueDate == tomorrow)
            {
                sent = await emailService.SendReturnReminderAsync(order.User, order, policy, cancellationToken);
            }
            else if (dueDate == today)
            {
                sent = await emailService.SendDueTodayWarningAsync(order.User, order, policy, cancellationToken);
            }
            else
            {
                var lateDays = (today - dueDate).Days;
                sent = await emailService.SendOverdueWarningAsync(order.User, order, policy, lateDays, cancellationToken);
            }

            if (sent)
            {
                order.ReturnReminderSentAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
