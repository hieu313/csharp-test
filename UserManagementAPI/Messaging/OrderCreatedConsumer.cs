using System.Text.Json;
using MediatR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using UserManagementAPI.Features;
using UserManagementAPI.Messaging.Events;

namespace UserManagementAPI.Messaging;

public class OrderCreatedConsumer(
    IConfiguration config,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderCreatedConsumer> logger) : BackgroundService
{
    // quầy phân loại thư: nhận tất cả thư gửi đến exchange "orders" có routing key "order.created"
    private const string Exchange = "orders";
    // hộp thư của Phòng Người dùng
    private const string Queue = "user-service.order-created";
    // nhãn thư mà hộp này nhận
    private const string RoutingKey = "order.created";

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
                _connection = await factory.CreateConnectionAsync("user-service", stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested) // khi app shutdown thì dừng retry
            {
                logger.LogWarning(ex, "Cannot connect to RabbitMQ, retry in 5 seconds");
                await Task.Delay(5000, stoppingToken);
            }
        }
        // Tạo channel
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
        // đảm bảo quầy phân loại tồn tại
        await _channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);
        // đảm bảo hộp thư tồn tại
        await _channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        // ghi vào sổ: thư "order.created" → hộp này
        await _channel.QueueBindAsync(Queue, Exchange, RoutingKey, cancellationToken: stoppingToken);
        // chỉ cầm 1 lá thư chưa ký mỗi lần
        await _channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += (_, args) => HandleMessageAsync(_channel, args, stoppingToken);
        await _channel.BasicConsumeAsync(Queue, autoAck: false, consumer, stoppingToken);
    }

    // Xử lý thư: tăng orderCount của user, ghi messageId vào ProcessedMessages để tránh xử lý trùng
    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken ct)
    {
        try
        {
            var message = JsonSerializer.Deserialize<OrderCreated>(args.Body.Span);
            if (message == null)
            {
                logger.LogError("OrderCreated message is empty");
                // Nack: báo broker rằng thư không hợp lệ (trống), KHÔNG retry
                await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
                return;
            }

            // thư hợp lệ
            using var scope = scopeFactory.CreateScope();
            // Lấy mediator từ DI container
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            // tăng orderCount của user, ghi messageId vào ProcessedMessages để tránh xử lý trùng
            await mediator.Send(new HandleOrderCreated.Command(message.MessageId, message.CustomerId), ct);
            // Ack: báo broker rằng thư đã xử lý xong, KHÔNG retry
            await channel.BasicAckAsync(args.DeliveryTag, false, ct);
            logger.LogInformation("Handled OrderCreated for order {OrderId}", message.OrderId);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "OrderCreated message is invalid");
            // Nack: báo broker rằng thư không hợp lệ (không phải JSON hợp lệ), KHÔNG retry
            await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // thư không có lỗi, nhưng xử lý thất bại (ví dụ DB lỗi), retry sau 5 giây
            logger.LogError(ex, "Handle OrderCreated failed, retry in 5 seconds");
            await Task.Delay(5000, ct);
            await channel.BasicNackAsync(args.DeliveryTag, false, true, ct);
        }
    }

    // Dọn dẹp channel và connection khi app shutdown
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel != null) await _channel.DisposeAsync();
        if (_connection != null) await _connection.DisposeAsync();
    }
}
