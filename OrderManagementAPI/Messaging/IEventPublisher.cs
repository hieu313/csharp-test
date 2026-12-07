using System.Text;
using RabbitMQ.Client;

namespace OrderManagementAPI.Messaging;

// người gửi thư của Phòng Đơn hàng: chỉ cần đưa thư và nhãn, không cần biết ai sẽ nhận
public interface IEventPublisher
{
    Task PublishAsync(string routingKey, string type, string payload, Guid messageId, string? correlationId, CancellationToken ct = default);
}

public sealed class RabbitMqPublisher(IConfiguration config) : IEventPublisher, IAsyncDisposable
{
    // quầy phân loại thư: mọi thư của Phòng Đơn hàng đều gửi đến quầy này
    private const string Exchange = "orders";

    // quầy chỉ có 1 cửa gửi: từng người xếp hàng gửi lần lượt (channel KHÔNG thread-safe)
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(string routingKey, string type, string payload, Guid messageId, string? correlationId, CancellationToken ct = default)
    {
        // ruột thư: nội dung event dạng JSON
        var body = Encoding.UTF8.GetBytes(payload);
        // phong bì: thông tin ghi bên ngoài lá thư
        var props = new BasicProperties
        {
            // mã số của lá thư
            MessageId = messageId.ToString(),
            CorrelationId = correlationId,
            // loại thư, ví dụ "OrderCreated"
            Type = type,
            // ruột thư viết bằng JSON
            ContentType = "application/json",
            // thư bảo đảm: bưu điện (broker) cất vào tủ (ghi xuống đĩa), restart không mất
            DeliveryMode = DeliveryModes.Persistent,
        };

        // xếp hàng chờ đến lượt
        await _lock.WaitAsync(ct);
        try
        {
            var channel = await GetChannelAsync(ct);
            // gửi thư kèm nhãn (routing key) rồi đứng chờ biên nhận (publisher confirms):
            // bưu điện xác nhận đã nhận thì mới xong, từ chối (nack) thì ném exception
            // mandatory: true -> chưa có hộp thư nào nhận nhãn này thì thư bị trả lại (ném exception), outbox sẽ gửi lại sau
            await channel.BasicPublishAsync(Exchange, routingKey, mandatory: true, props, body, ct);
        }
        // gửi xong hay lỗi đều nhường cửa cho người sau
        finally { _lock.Release(); }
    }

    // có thư cần gửi mới ra bưu điện (lazy): app vẫn khởi động được lúc RabbitMQ chưa sẵn sàng
    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        // cửa gửi đang mở thì dùng lại
        if (_channel is { IsOpen: true }) return _channel;

        var factory = new ConnectionFactory
        {
            Uri = new Uri(config["Service:RabbitMq"] ?? throw new InvalidOperationException("Service:RabbitMq is not configured")),
            // đường đến bưu điện bị đứt (mất kết nối) thì tự nối lại
            AutomaticRecoveryEnabled = true,
        };
        // mở đường đến bưu điện (connection), đã có thì dùng lại
        _connection ??= await factory.CreateConnectionAsync("order-service", ct);
        // mở cửa gửi (channel), yêu cầu có biên nhận cho từng lá thư
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);

        // đảm bảo quầy phân loại tồn tại (phân theo nhãn, restart không mất)
        // hộp thư (queue) và sổ phân thư (binding) để bên nhận tự lo
        await _channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        return _channel;
    }

    // Dọn dẹp channel và connection khi app shutdown
    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}