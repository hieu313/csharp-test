using System.Text.Json;
using MediatR;
using OrderManagementAPI.Features;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace OrderManagementAPI.Messaging;

public class CancelExpiredOrdersConsumer(
    IConfiguration config,
    IServiceScopeFactory scopeFactory,
    ILogger<CancelExpiredOrdersConsumer> logger) : BackgroundService
{
    private const string Exchange = "jobs";
    private const string Queue = "order-service.cancel-expired-orders";
    private const string RoutingKey = "orders.cancel-expired";
    private const string DeadLetterQueue = "order-service.cancel-expired-orders.dead-letter";
    private const int MaxAttempts = 5;

    private IConnection? _connection;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(config["Service:RabbitMq"] ??
                          throw new InvalidOperationException("Service:RabbitMq is not configured"))
        };

        while (_connection == null)
        {
            try
            {
                _connection = await factory.CreateConnectionAsync("order-service-consumer", stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Cannot connect to RabbitMQ, retry in 5 seconds");
                await Task.Delay(5000, stoppingToken);
            }
        }

        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await _channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);
        await _channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);

        var queueArguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = "",
            ["x-dead-letter-routing-key"] = DeadLetterQueue
        };
        await _channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, arguments: queueArguments, cancellationToken: stoppingToken);
        await _channel.QueueBindAsync(Queue, Exchange, RoutingKey, cancellationToken: stoppingToken);
        await _channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += (_, args) => HandleMessageAsync(_channel, args, stoppingToken);
        await _channel.BasicConsumeAsync(Queue, autoAck: false, consumer, stoppingToken);
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken ct)
    {
        using var logScope = logger.BeginScope("CorrelationId:{CorrelationId}", args.BasicProperties.CorrelationId);
        try
        {
            var message = JsonSerializer.Deserialize<CancelExpiredOrdersMessage>(args.Body.Span);
            if (message == null)
            {
                logger.LogError("CancelExpiredOrders message is empty");
                await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
                return;
            }

            var cancelledCount = await ProcessWithRetryAsync(message, ct);
            await channel.BasicAckAsync(args.DeliveryTag, false, ct);
            logger.LogInformation("Cancelled {Count} orders created before {ExpiredBefore}", cancelledCount, message.ExpiredBefore);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "CancelExpiredOrders message is invalid");
            await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Handle CancelExpiredOrders failed, move to dead letter queue");
            await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
        }
    }

    private async Task<int> ProcessWithRetryAsync(CancelExpiredOrdersMessage message, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                return await mediator.Send(new CancelExpiredOrders.Command(message.ExpiredBefore), ct);
            }
            catch (Exception ex) when (attempt < MaxAttempts && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Handle CancelExpiredOrders failed (attempt {Attempt}/{MaxAttempts}), retry in 5 seconds", attempt, MaxAttempts);
                await Task.Delay(5000, ct);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel != null) await _channel.DisposeAsync();
        if (_connection != null) await _connection.DisposeAsync();
    }
}
