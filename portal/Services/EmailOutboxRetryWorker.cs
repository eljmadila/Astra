using AspnetCoreMvcFull.Entities;

namespace AspnetCoreMvcFull.Services;

public sealed class EmailOutboxRetryWorker : BackgroundService
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailOutboxRetryWorker> _logger;

    public EmailOutboxRetryWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<EmailOutboxRetryWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(RetryInterval, stoppingToken);

                using var scope = _scopeFactory.CreateScope();
                var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();
                var failedItems = await notificationService.GetRetryableEmailOutboxItemsAsync(cancellationToken: stoppingToken);

                foreach (var item in failedItems)
                {
                    await notificationService.RetryOutboxItemAsync(item.Id, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Email outbox retry cycle failed.");
            }
        }
    }
}
