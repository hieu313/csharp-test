using JobService.Messaging;

namespace JobService.Jobs;

public class CancelExpiredOrdersJob(IMessagePublisher publisher, ILogger<CancelExpiredOrdersJob> logger)
{
    private const int ExpirationHours = 24;

    public async Task RunAsync(CancellationToken ct)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        var message = new CancelExpiredOrdersMessage(DateTime.UtcNow.AddHours(-ExpirationHours));

        await publisher.PublishAsync("orders.cancel-expired", message, correlationId, ct);
        logger.LogInformation("Requested to cancel orders created before {ExpiredBefore}, CorrelationId:{CorrelationId}",
            message.ExpiredBefore, correlationId);
    }
}
