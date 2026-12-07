using System.Text.Json;
using MediatR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using UserManagementAPI.Features;
using UserManagementAPI.Messaging.Events;

namespace UserManagementAPI.Messaging;

// người nhận thư của Phòng Người dùng: chờ thư "order.created" từ Phòng Đơn hàng, mỗi đơn mới thì tăng orderCount của user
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
    // hộp thư lỗi (DLQ): chứa thư không xử lý được, để kiểm tra hoặc xử lý lại sau
    private const string DeadLetterQueue = "user-service.order-created.dead-letter";
    // mỗi lá thư được xử lý tối đa 5 lần (tính cả lần đầu), vẫn lỗi thì chuyển sang hộp thư lỗi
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

        // bưu điện (broker) chưa mở cửa thì chờ 5 giây rồi thử lại, đến khi kết nối được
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
        // đảm bảo hộp thư lỗi tồn tại trước: chưa có hộp này thì thư lỗi chuyển sang sẽ bị mất
        await _channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);

        // dặn bưu điện: thư bị từ chối (nack, requeue: false) ở hộp chính thì chuyển sang hộp thư lỗi
        // exchange "" là default exchange: đưa thẳng thư vào queue có tên trùng với routing key, nên không cần tạo binding
        var queueArguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = "",
            ["x-dead-letter-routing-key"] = DeadLetterQueue
        };
        // đảm bảo hộp thư tồn tại
        // queue đã tạo từ trước với arguments khác thì broker báo lỗi 406 PRECONDITION_FAILED, phải xóa queue cũ rồi tạo lại
        await _channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, arguments: queueArguments, cancellationToken: stoppingToken);
        // ghi vào sổ: thư "order.created" → hộp này
        await _channel.QueueBindAsync(Queue, Exchange, RoutingKey, cancellationToken: stoppingToken);
        // chỉ cầm 1 lá thư chưa ký mỗi lần
        await _channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += (_, args) => HandleMessageAsync(_channel, args, stoppingToken);
        // autoAck: false -> xử lý xong mới tự tay ký nhận, app chết giữa chừng thì bưu điện giao lại thư
        await _channel.BasicConsumeAsync(Queue, autoAck: false, consumer, stoppingToken);
    }

    // Xử lý thư: tăng orderCount của user, ghi messageId vào ProcessedMessages để tránh xử lý trùng
    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken ct)
    {
        using var logScope = logger.BeginScope("CorrelationId:{CorrelationId}", args.BasicProperties.CorrelationId);
        try
        {
            var message = JsonSerializer.Deserialize<OrderCreated>(args.Body.Span);
            if (message == null)
            {
                logger.LogError("OrderCreated message is empty");
                // Nack: báo broker rằng thư không hợp lệ (trống), KHÔNG retry, chuyển sang hộp thư lỗi
                await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
                return;
            }

            // thư hợp lệ
            await ProcessWithRetryAsync(message, ct);
            // Ack: báo broker rằng thư đã xử lý xong, KHÔNG retry
            await channel.BasicAckAsync(args.DeliveryTag, false, ct);
            logger.LogInformation("Handled OrderCreated for order {OrderId}", message.OrderId);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "OrderCreated message is invalid");
            // Nack: báo broker rằng thư không hợp lệ (không phải JSON hợp lệ), KHÔNG retry, chuyển sang hộp thư lỗi
            await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
        }
        // đã thử đủ số lần mà vẫn lỗi: chuyển sang hộp thư lỗi để không chặn các thư phía sau
        // app đang shutdown thì không bắt: thư chưa ký nhận, bưu điện sẽ giao lại sau
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Handle OrderCreated failed, move to dead letter queue");
            await channel.BasicNackAsync(args.DeliveryTag, false, false, ct);
        }
    }

    // Xử lý thư, lỗi thì thử lại ngay tại chỗ (không trả thư về hộp)
    // trong lúc thử lại vẫn cầm lá thư này, nên các thư sau phải chờ (prefetch = 1)
    private async Task ProcessWithRetryAsync(OrderCreated message, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // mỗi lần thử dùng scope mới: DbContext của lần lỗi trước có thể còn giữ dữ liệu dở dang
                using var scope = scopeFactory.CreateScope();
                // Lấy mediator từ DI container
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                // tăng orderCount của user, ghi messageId vào ProcessedMessages để tránh xử lý trùng
                await mediator.Send(new HandleOrderCreated.Command(message.MessageId, message.CustomerId), ct);
                return;
            }
            // lần thử cuối thì không bắt, để exception thoát ra cho HandleMessageAsync chuyển thư sang hộp lỗi
            catch (Exception ex) when (attempt < MaxAttempts && !ct.IsCancellationRequested)
            {
                // thư không có lỗi, nhưng xử lý thất bại (ví dụ DB lỗi), retry sau 5 giây
                logger.LogWarning(ex, "Handle OrderCreated failed (attempt {Attempt}/{MaxAttempts}), retry in 5 seconds", attempt, MaxAttempts);
                await Task.Delay(5000, ct);
            }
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
