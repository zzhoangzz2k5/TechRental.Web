namespace TechRental.Web.Modules.Operations;

public sealed class OrderExpirationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderExpirationBackgroundService> _logger;

    public OrderExpirationBackgroundService(IServiceScopeFactory scopeFactory, ILogger<OrderExpirationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var expirationService = scope.ServiceProvider.GetRequiredService<OrderExpirationService>();
                var cancelled = await expirationService.CancelExpiredOrdersAsync(stoppingToken);
                if (cancelled > 0)
                {
                    _logger.LogInformation("Auto-cancelled {Count} unpaid rental orders exceeding the payment window.", cancelled);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Unpaid order expiration cycle failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
