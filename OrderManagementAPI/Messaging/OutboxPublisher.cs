using OrderManagement.Repositories;

namespace OrderManagementAPI.Messaging;

// người đưa thư của Phòng Đơn hàng: định kỳ mở khay thư chờ gửi (bảng outbox), mang từng lá ra bưu điện (broker)
// đơn hàng và thư được lưu cùng 1 transaction, nên bưu điện đóng cửa thì thư vẫn nằm trong khay, KHÔNG mất
public class OutboxPublisher(
    IServiceScopeFactory scopeFactory,
    IEventPublisher publisher,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    // mỗi chuyến lấy tối đa 20 lá, còn lại để chuyến sau
    private const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingMessagesAsync(stoppingToken);
            }
            // gửi lỗi (ví dụ RabbitMQ chưa sẵn sàng) thì chỉ ghi log, KHÔNG để vòng lặp dừng
            // app đang shutdown thì không bắt, để exception thoát ra ngoài
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Publish outbox messages failed, retry in 5 seconds");
            }

            // nghỉ 5 giây rồi đi chuyến tiếp theo, dù chuyến trước thành công hay lỗi
            await Task.Delay(5000, stoppingToken);
        }
    }

    private async Task PublishPendingMessagesAsync(CancellationToken ct)
    {
        // BackgroundService là singleton, còn repository và DbContext là scoped: phải tự tạo scope cho mỗi chuyến
        using var scope = scopeFactory.CreateScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var messages = await outbox.GetPendingAsync(BatchSize, ct);
        // gửi lần lượt, 1 lá lỗi thì dừng cả chuyến: lá đó và các lá sau vẫn nằm trong khay, chuyến sau gửi lại
        foreach (var message in messages)
        {
            using var logScope = logger.BeginScope("CorrelationId:{CorrelationId}", message.CorrelationId);
            // chờ bưu điện xác nhận đã nhận thư, rồi mới đánh dấu đã gửi
            await publisher.PublishAsync(message.RoutingKey, message.Type, message.Payload, message.Id, message.CorrelationId, ct);
            message.MarkAsProcessed();
            // lưu ngay sau từng lá: lá sau lỗi thì lá trước không bị gửi lại
            // app chết sau khi gửi nhưng trước khi lưu thì thư bị gửi trùng (at-least-once), bên nhận dựa vào MessageId để bỏ qua
            await uow.SaveChangesAsync(ct);
            logger.LogInformation("Published {Type} message {MessageId}", message.Type, message.Id);
        }
    }
}
