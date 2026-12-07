using System.Text.Json;
using RabbitMQ.Client;

namespace JobService.Messaging;

public interface IMessagePublisher
{
    Task PublishAsync<T>(string routingKey, T message, string correlationId, CancellationToken ct = default);
}

public sealed class RabbitMqPublisher(IConfiguration config) : IMessagePublisher, IAsyncDisposable
{
    private const string Exchange = "jobs";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync<T>(string routingKey, T message, string correlationId, CancellationToken ct = default)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(message);
        var props = new BasicProperties
        {
            MessageId = Guid.NewGuid().ToString(),
            CorrelationId = correlationId,
            Type = typeof(T).Name,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        await _lock.WaitAsync(ct);
        try
        {
            var channel = await GetChannelAsync(ct);
            await channel.BasicPublishAsync(Exchange, routingKey, mandatory: true, props, body, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true }) return _channel;

        var factory = new ConnectionFactory
        {
            Uri = new Uri(config["Service:RabbitMq"] ??
                          throw new InvalidOperationException("Service:RabbitMq is not configured"))
        };
        _connection ??= await factory.CreateConnectionAsync("job-service", ct);
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);

        await _channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        return _channel;
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel != null) await _channel.DisposeAsync();
        if (_connection != null) await _connection.DisposeAsync();
    }
}
