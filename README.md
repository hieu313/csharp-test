## 0.

1. API với MVC
2. Error handler
3. Thêm repository: tách thao tác theo entity
4. Unit of Work: quản lý các repository dùng chung 1 dbcontext và quyết định khi nào commit
5. Tách thành CQRS
6. Thêm bus mediar
7. CancellationToken truyền xuống repository để hủy operation đang chạy khi client ngắt kết nối. Nếu không truyền ct xuống, dù client đã ngắt, server vẫn tiếp tục chạy query DB, tính toán, commit transaction.
8. merge command + handler theo nest class
9. Tối ưu với error code
10. S trong SOLID (1 handle xử lý trong CQRS thường là 3 phần: validate (params, business logic), handle logic, return response)
11. FluentValidation
12. thêm try catch block + rollback để rõ hơn trong handle (mặc dù trong uow đã có DisposeAsync + await using: sẽ rollback ngay khi có throw)
13. configuration
    - `dotnet user-secrets init`: tạo GUID là định danh thư mục chứa secret của project, lúc build, nó được nhúng vào dưới dạng attr, runtime đọc attr này để biết cần mở thư mục secret nào, nó chỉ tránh commit nhầm, lưu ở plain text, chứ không mã hoá.
    - Nhưng chỉ dùng được trong Development, còn Production thì phải truyền confg bằng env var
    - Thứ tự nạp (nạp sau ghi đè nạp trước, càng về sau ưu tiên càng cao):
      `appsettings.json` -> `appsettings.{Environment}.json` -> `User Secrets` -> `Environment variables` -> `Command-line args`
14. Result pattern
15. middleware
    - Pipeline là chuỗi lồng nhau: mỗi middleware bọc middleware phía sau.
    - Request đi vào theo thứ tự đăng ký, response đi ra theo thứ tự ngược lại.
    - `UseExceptionHandler` phải đặt ở **đầu pipeline**: nó chỉ bắt được exception từ các middleware **nằm sau** nó.
    - Đặt thấp thì exception từ middleware phía trên nó không được bắt. Middleware nằm trong handler sẽ bị exception cắt ngang: code sau `await next()` không chạy (muốn luôn chạy thì dùng `try/finally`).
    - Middleware nằm ngoài handler luôn thấy response cuối (vd. 500 đã được xử lý). `[logging]`

      ```
      Handler ở dưới A, B  → log: A vào, B vào, B ra, A ra 500 (stack trace ngắn)
      Handler ở trên A, B  → log: A vào, B vào, không có "ra"  (stack trace có 2 frame của A, B)
      ```

- Middleware:

```cs
app.UseMiddleware<CorrelationIdMiddleware>();   // 1. gán ID request
app.UseMiddleware<RequestLoggingMiddleware>();  // 2. log request
app.UseExceptionHandler();        // 1. ngoài cùng: bắt mọi exception phía sau
app.UseHsts();                    //    (chỉ Production)
app.UseHttpsRedirection();        // 2.
app.UseCors();                    // 3. trước Auth
app.UseAuthentication();          // 4. "bạn là ai"  (trước Authorization)
app.UseAuthorization();           // 5. "bạn được làm gì"
app.UseRateLimiter();             // 6. sau Auth nếu limit theo user
app.MapControllers();             // 7. endpoint
```

17. logging

- Dùng template: `logger.LogInformation("Tạo đơn {OrderId} cho {CustomerId}", order.Id, req.CustomerId);`
- không dùng nội suy, do template hỗ trợ Structured (ví dụ json), và hiệu năng
- Logging Middleware:

* Gắn 1 id cho mỗi request để lần theo log, error response và (sau này) các service khác.
* Client/gateway gửi X-Correlation-Id thì dùng lại, không có thì tự tạo.
* Lưu vào HttpContext.TraceIdentifier để mọi chỗ khác đọc được (exception handler, ProblemDetails...).
* Trả lại qua response header + đưa vào log scope.

## 2.

- `using var x = ...; / using (...) { } (statement)` ~ `try-with-resources`: Tự động giải phóng resource

## 2. Vòng đời req

- Pipeline theo kiểu lồng nhau nên res đi ngược lại qua các middleware

```
Client
  │
  ▼
Kestrel (web server)
  │
  ▼
Middleware pipeline (theo thứ tự đăng ký)
  ├─ ExceptionHandler
  ├─ HTTPS Redirection
  ├─ Static Files
  ├─ Routing            ← match endpoint
  ├─ CORS
  ├─ Authentication     ← xác định "bạn là ai"
  ├─ Authorization      ← xác định "bạn được làm gì"
  └─ Endpoint execution
        │
        ▼
   Filter pipeline (MVC/Controller)
     Authorization → Resource → [Model Binding + Validation]
     → Action Filter → Action → Result Filter
        │
        ▼
   Controller Action → Service / MediatR Handler → Repository (EF Core)
        │
        ▼
   Response đi ngược lại qua các middleware
```

```
# order_management_db_init tự chạy data/init.sql sau khi DB healthy (bỏ qua nếu schema đã có)
docker compose up -d --build

# reset DB, chạy lại init từ đầu
docker compose down -v && docker compose up -d --build

```

get user by id
call từ order sang user check user id tồn tại
call từ user lấy order
refít

## 3. Refit & nhiều services gọi lẫn nhau (sync)

### 1. Setup

#### 1.1 Package

```bash
dotnet add package Refit.HttpClientFactory
dotnet add package Microsoft.Extensions.Http.Resilience
```

#### 1.2 Thêm env (tránh config cứng trong Program.cs)

- port lấy từ `OrderManagementAPI/Properties/launchSettings.json` (chỉ cần khi chạy `dotnet run`)

```json
{
  "Service": {
    "OrderApi": "http://localhost:5077"
  }
}
```

- Còn với docker thì `Service__OrderApi=http://order_management_api:8080`

* container .NET khác mặc định nghe `port 8080` khớp với `EXPOSE 8080` trong Dockerfile
* 8081:8080 trong compose là ánh xạ cho máy host gọi vào, container khác không dùng port 8081
* Các container gọi nhau bằng tên service và cổng bên trong container, tức order_management_api:8080.

#### 1.3 Định nghĩa thêm api client trong service

```cs
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal partial class OrderApiJsonContext : JsonSerializerContext;
```

- IOrderApi.cs

```cs
using Refit;
public interface IOrderApi
{
    // GET /api/orders?customerId=...&page=1&limit=20 (tự động map query string từ tên param)
    [Get("/api/orders")]
    Task<PagedResponse<OrderResponseDto>> GetOrdersByCustomerAsync(
        Guid customerId,
        int page = 1,
        int limit = 20,
        CancellationToken cancellationToken = default);
}

```

- Program.cs

```cs
builder.Services
    .AddRefitGeneratedClient<IOrderApi>(OrderApiJsonContext.Default)
    .ConfigureHttpClient(c =>
    {
        c.BaseAddress = new Uri(builder.Configuration["Service:OrderApi"] ??
                                throw new InvalidOperationException("Service:OrderApi is not configured"));
    })
    .AddStandardResilienceHandler(); // retry + timeout + circuit breaker cho call sang OrderApi
```

## 4. Queue (async)

```
Order Service ──publish──► exchange "orders" (topic)
                               │ routing key: order.created
                               ▼
                   queue "user-service.order-created"
                               │ consume
                               ▼
                   OrderCreatedConsumer ──► MediatR Command ──► DB
                               │ (lỗi)
                               ▼
              queue "user-service.order-created.dead-letter" (hiện chưa có gì xử lý cái này, chờ user xem)
```

### 1. Khái niệm cơ bản

| Khái niệm            | Ví dụ bưu điện                                                                 |
| -------------------- | ------------------------------------------------------------------------------ |
| Producer             | Người gửi thư                                                                  |
| Exchange             | Nhân viên phân loại thư ở quầy tiếp nhận                                       |
| Queue                | Hộp thư của từng người nhận                                                    |
| Binding              | Quy tắc ghi trong sổ của nhân viên: "thư có mã X thì bỏ vào hộp Y"             |
| Consumer             | Người nhận, ra hộp thư lấy thư về đọc                                          |
| Connection / Channel | Con đường tới bưu điện / các làn đi trên con đường đó                          |
| Routing key          | Thông tin ghi trên phong bì (mã phường, mã khu vực...)                         |
| Message              | Lá thư: phần ruột (body) và thông tin ngoài phong bì (properties, routing key) |
| Broker               | Bưu điện, ở đây là RabbitMQ server                                             |

Nhân viên phân loại (exchange) đọc phong bì, đối chiếu với sổ quy tắc (binding) rồi bỏ thư vào đúng hộp.

So sánh routing key và binding key:

|             | Ai đặt                 | Đặt ở đâu                         | Vai trò                    |
| ----------- | ---------------------- | --------------------------------- | -------------------------- |
| Routing key | Producer               | Gắn vào mỗi message khi publish   | "Địa chỉ" của message      |
| Binding key | Người khai báo binding | Gắn vào liên kết exchange → queue | "Điều kiện nhận" của queue |

Các loại exchange:

| Loại                      | Cách phân thư                                           | Ví dụ                                              |
| ------------------------- | ------------------------------------------------------- | -------------------------------------------------- |
| Direct                    | Routing key trùng khớp hoàn toàn với binding key        | `order.created` chỉ vào queue bind `order.created` |
| Topic (project đang dùng) | Khớp theo mẫu: `*` là đúng 1 từ, `#` là 0 hoặc nhiều từ | `order.*` nhận `order.created`, `order.cancelled`  |
| Fanout                    | Bỏ qua routing key, gửi cho mọi queue đã bind           | Phát tờ rơi cho tất cả hộp thư                     |
| Headers                   | So khớp theo headers của message thay vì routing key    | `type=invoice`, `region=hn`                        |

Độ tin cậy khi gửi và nhận:

| Khái niệm               | Ví dụ bưu điện                                      | Ý nghĩa                                                                                           |
| ----------------------- | --------------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| Ack                     | Ký nhận "đã xử lý xong"                             | Broker xóa message khỏi queue                                                                     |
| Nack                    | Báo "không xử lý được"                              | `requeue: true` trả lại queue, `requeue: false` bỏ message (hoặc chuyển sang DLQ nếu có cấu hình) |
| Prefetch (QoS)          | Số thư tối đa được cầm trên tay khi chưa ký nhận    | `1` là xử lý xong một message mới nhận message tiếp theo                                          |
| Durable                 | Quầy và hộp thư vẫn còn sau khi bưu điện mở cửa lại | Exchange/queue không mất khi broker restart                                                       |
| Persistent              | Thư được cất vào tủ thay vì để trên bàn             | Message được ghi xuống đĩa, cần đi kèm queue durable                                              |
| Publisher confirm       | Bưu điện báo lại "đã tiếp nhận thư"                 | Producer biết broker đã nhận message                                                              |
| Dead letter queue (DLQ) | Hộp chứa thư không xử lý được                       | Giữ message lỗi để kiểm tra hoặc xử lý lại                                                        |
| Idempotency             | Nhận trùng một lá thư thì chỉ xử lý một lần         | Lưu `MessageId` vào bảng `ProcessedMessages` để bỏ qua message trùng                              |

### 2. Vấn đề khi làm thuần pub/sub

1. Outbox pattern

- Trước đây CreateOrder lưu đơn xong mới publish, nên RabbitMQ chết đúng lúc đó là mất event. Đã sửa bằng outbox (chi tiết ở mục 3):

* Lưu đơn và event vào bảng OutboxMessages trong cùng một transaction.
* Một BackgroundService đọc bảng này, publish, rồi đánh dấu đã gửi.

2. Dead letter queue

Trước đây JSON hỏng bị bỏ hẳn, còn lỗi khác thì thử lại vô hạn và chặn các message phía sau. Đã sửa bằng cách giới hạn số lần thử, quá thì chuyển sang DLQ (chi tiết ở mục 4).

3. Truyền Correlation ID giữa các service

Trước đây mỗi service có CorrelationIdMiddleware riêng, nhưng ID không được gửi kèm khi gọi Refit hay publish message, nên không lần được một request qua log của cả hai service. Đã sửa bằng cách truyền ID qua HTTP header, outbox và message (chi tiết ở mục 5).

### 3. Outbox pattern

1. Cơ bản

- Outbox pattern giải quyết bài toán dual write: một thao tác cần vừa ghi DB vừa publish message ra broker, mà hai hệ thống này không chung transaction.

- Thay vì publish trực tiếp, ghi event vào bảng outbox trong cùng transaction với dữ liệu nghiệp vụ. Một tiến trình riêng đọc bảng này rồi publish.

```
[Transaction]
  INSERT orders ...
  INSERT outbox (id, type, payload, created_at, processed_at = NULL)
[Commit]  <- cả hai cùng thành công hoặc cùng rollback

[Relay / BackgroundService]
  SELECT outbox WHERE processed_at IS NULL
  -> publish lên RabbitMQ
  -> đánh dấu processed_at = now()
```

- Giúp gì:

* Đảm bảo không mất event: DB đã commit thì event chắc chắn nằm trong outbox, relay sẽ gửi dù RabbitMQ down hay app crash.
* Không có event ma: DB rollback thì outbox cũng rollback.
* Tách rời nghiệp vụ khỏi broker: request của user không bị chậm hay lỗi vì RabbitMQ.
* Gần đúng thứ tự ghi nếu relay đọc theo created_at: created_at được gán trước khi commit, nên các request đồng thời vẫn có thể bị gửi lệch thứ tự.

- Chú ý:

* Outbox cho at-least-once, không phải exactly-once: relay có thể publish xong nhưng crash trước khi đánh dấu processed_at, lần sau gửi lại. Vì vậy consumer phải idempotent.

2. Triển khai

Cách triển khai hiện tại: polling - BackgroundService quét bảng mỗi 5 giây (OrderManagementAPI/Messaging/OutboxPublisher.cs)

Nhưng có vấn đề:

- Độ trễ: event có thể chờ tới khoảng 5 giây mới được gửi

```
t=0.0s   relay quét, không có gì -> ngủ 5 giây
t=0.1s   user tạo đơn hàng, outbox có 1 dòng pending
         ...relay vẫn đang ngủ...
t=5.0s   relay thức dậy, thấy dòng pending, publish
```

- Chạy nhiều instance sẽ đụng nhau: hai relay cùng đọc một dòng pending và cùng publish, gây gửi trùng nhiều hơn mức at-least-once tối thiểu. Với một instance thì không sao; nhiều instance cần cơ chế lock/claim trong GetPendingAsync
- Thứ tự: một message lỗi sẽ chặn các message sau trong chuyến, nên message sau không vượt lên trước, nhưng một message "độc" (payload không publish được) sẽ chặn cả outbox mãi. Nên có đếm số lần thử và đánh dấu failed sau N lần.
- Bảng phình to: chưa thấy job dọn các dòng đã processed.

Publisher confirm đã được bật trong OrderManagementAPI/Messaging/IEventPublisher.cs (`publisherConfirmationsEnabled` và `publisherConfirmationTrackingEnabled`):

- `await BasicPublishAsync` chờ broker xác nhận rồi mới trả về, nên outbox chỉ đánh dấu đã gửi khi broker đã nhận message.
- Message bị nack hoặc bị trả lại (`mandatory: true` mà không có queue nào nhận) thì ném `PublishException`, outbox sẽ gửi lại ở lượt sau.

### 4. Dead letter queue

1. Cơ bản

- Dead letter queue (DLQ) là queue chứa các message không xử lý được, để message lỗi không bị mất và cũng không chặn các message phía sau.
- Message không đi thẳng vào DLQ: broker gửi nó tới dead letter exchange (DLX), rồi DLX định tuyến vào DLQ như một message bình thường.

Message bị chuyển sang DLX khi:

| Trường hợp                                             | Project có dùng |
| ------------------------------------------------------ | --------------- |
| Consumer nack/reject với `requeue: false`              | Có              |
| Message hết hạn (TTL)                                  | Không           |
| Queue vượt giới hạn độ dài                             | Không           |
| Quá số lần giao lại (delivery limit, chỉ quorum queue) | Không           |

2. Triển khai

Code ở UserManagementAPI/Messaging/OrderCreatedConsumer.cs:

```csharp
// tạo DLQ trước
await _channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, ...);

// gắn DLX vào queue chính
var queueArguments = new Dictionary<string, object?>
{
    ["x-dead-letter-exchange"] = "",                     // default exchange
    ["x-dead-letter-routing-key"] = DeadLetterQueue      // tên DLQ
};
await _channel.QueueDeclareAsync(Queue, ..., arguments: queueArguments, ...);
```

Default exchange (`""`) đưa message vào queue có tên trùng với routing key, nên không cần tạo thêm exchange và binding.

Luồng xử lý:

```
user-service.order-created
  -> xử lý thành công         -> ack, xóa khỏi queue
  -> JSON hỏng / message trống -> nack (requeue: false) ngay, không thử lại -> DLQ
  -> lỗi khác (ví dụ DB lỗi)   -> thử tối đa 5 lần, cách nhau 5 giây
                                  -> vẫn lỗi: nack (requeue: false)         -> DLQ

DLQ: user-service.order-created.dead-letter
```

- JSON hỏng thì thử lại bao nhiêu lần cũng hỏng, nên chuyển luôn. Lỗi DB có thể tự hết, nên đáng thử lại.
- Thử lại ngay trong consumer, không dùng `requeue: true`: message trả về queue sẽ được giao lại ngay, và phải tự tìm cách đếm số lần thử.

3. Kiểm tra và xử lý lại

- Thử nghiệm: mở http://localhost:15672, vào exchange `orders`, publish message có routing key `order.created` và payload `abc`. Message phải xuất hiện trong DLQ.
- Xem lý do: header `x-death` của message trong DLQ ghi queue gốc, lý do (`rejected`) và số lần. Chi tiết exception nằm trong log của UserManagementAPI.
- Xử lý lại: sửa nguyên nhân trước, rồi chuyển message từ DLQ về `user-service.order-created` bằng Move messages trong trang của DLQ. Chức năng này cần bật plugin:

```bash
docker exec rabbitmq rabbitmq-plugins enable rabbitmq_shovel rabbitmq_shovel_management
```

- Xử lý lại không làm orderCount bị cộng trùng, vì consumer kiểm tra `MessageId` trong bảng `ProcessedMessages`.

4. Message vào DLQ rồi ai xử lý?

Hiện chưa có gì xử lý tự động: DLQ không có consumer, message nằm đó đến khi người vận hành vào xem và quyết định. Đây là chủ đích, vì message đã thử 5 lần vẫn lỗi hoặc JSON hỏng thì chạy lại ngay thường cũng vô ích.

```
DLQ ──(người kiểm tra, sửa nguyên nhân)──► queue chính ──► OrderCreatedConsumer
```

| Nguyên nhân             | Cách xử lý                                            |
| ----------------------- | ----------------------------------------------------- |
| Lỗi tạm thời (DB ngừng) | Chờ DB chạy lại, rồi chuyển message về queue chính    |
| Bug trong consumer      | Sửa code, deploy, rồi chuyển message về queue chính   |
| Message hỏng (sai JSON) | Sửa bên gửi, message cũ thì xóa hoặc gửi lại bản đúng |

Các cách tổ chức, từ đơn giản đến phức tạp:

- Thủ công: dùng Move messages như ở trên, đủ cho project này.
- Cảnh báo: báo qua Slack/email khi DLQ có message. Hệ thống thật nên có ít nhất mức này.
- Consumer riêng cho DLQ: lưu message lỗi vào bảng DB, kèm trang admin có nút "Gửi lại".

Không nên tự động đẩy mọi message từ DLQ về queue chính: message hỏng sẽ chạy vòng mãi giữa hai queue, quay lại đúng vấn đề thử lại vô hạn.

5. Chú ý

- Queue đã tồn tại thì không đổi được arguments: khai báo lại sẽ lỗi `406 PRECONDITION_FAILED`. Xử lý hết message còn lại rồi xóa queue cũ một lần (lệnh này xóa cả message bên trong):

```bash
docker exec rabbitmq rabbitmqctl delete_queue user-service.order-created
```

- DB ngừng lâu hơn khoảng 20 giây thì message hợp lệ cũng lần lượt vào DLQ, phải tự chuyển lại sau khi DB chạy.
- Prefetch là 1, nên trong lúc thử lại một message, các message sau phải chờ.
- Chưa có cảnh báo cho DLQ: phải tự vào kiểm tra, nếu không message lỗi sẽ nằm đó mãi.

### 5. Correlation ID

1. Cơ bản

- Correlation ID là một mã đi theo request qua mọi service. Lọc log theo mã này là thấy toàn bộ đường đi của request, kể cả phần xử lý bất đồng bộ qua queue.
- Giống mã vận đơn: thư qua bao nhiêu chặng vẫn giữ một mã để tra cứu.

|                | Trả lời câu hỏi                    | Phạm vi                                         |
| -------------- | ---------------------------------- | ----------------------------------------------- |
| Correlation ID | Việc này bắt nguồn từ request nào? | Cả luồng, nhiều message có thể chung một mã     |
| Message ID     | Message này đã xử lý chưa?         | Từng message, dùng để chống trùng (idempotency) |

2. Luồng đi

```
Client ──X-Correlation-Id: abc (không có thì tự tạo)──► Order API
                                                          │
             ┌────────────────────────────────────────────┤
             │ sync (Refit)                               │ async (queue)
             ▼                                            ▼
   header X-Correlation-Id                  cột OutboxMessages.correlation_id
             │                                            │ OutboxPublisher
             ▼                                            ▼
         User API                           property CorrelationId của message
                                                          │
                                                          ▼
                                            OrderCreatedConsumer (User API)
```

| Chặng            | Code                                   | Cách truyền                                                    |
| ---------------- | -------------------------------------- | -------------------------------------------------------------- |
| Nhận request     | `CorrelationIdMiddleware`              | Đọc header hoặc tạo mới, lưu vào `HttpContext.TraceIdentifier` |
| Gọi service khác | `CorrelationIdHandler`                 | Gắn header `X-Correlation-Id` vào request của Refit            |
| Ghi outbox       | `CreateOrder`                          | Lưu vào cột `correlation_id` cùng transaction với đơn hàng     |
| Publish          | `OutboxPublisher`, `RabbitMqPublisher` | Gắn vào `BasicProperties.CorrelationId`                        |
| Consume          | `OrderCreatedConsumer`                 | Đọc từ `args.BasicProperties.CorrelationId`                    |

3. Triển khai

Gắn vào mọi call của Refit bằng `DelegatingHandler`, không phải truyền tay ở từng API:

```csharp
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<CorrelationIdHandler>();
builder.Services.AddRefitGeneratedClient<IUserApi>(...)
    .AddHttpMessageHandler<CorrelationIdHandler>() // đặt TRƯỚC resilience handler
    .AddStandardResilienceHandler();
```

Handler đăng ký trước nằm ngoài, nên `CorrelationIdHandler` chỉ chạy một lần dù resilience handler retry nhiều lần. Đặt ngược lại thì mỗi lần retry sẽ thêm header một lần nữa.

Phải lưu vào outbox vì `OutboxPublisher` chạy nền: lúc publish, request đã kết thúc và không còn `HttpContext` để đọc.

Đưa vào log bằng scope, mọi dòng log bên trong đều có mã:

```csharp
using var logScope = logger.BeginScope("CorrelationId:{CorrelationId}", correlationId);
```

Console chỉ in scope khi bật `IncludeScopes: true` (đang bật trong `appsettings.Development.json` của cả 2 service).

4. Kiểm tra

```bash
curl -i -X POST http://localhost:5077/api/orders \
  -H 'Content-Type: application/json' \
  -H 'X-Correlation-Id: test-123' \
  -d '{"customerId":"20000000-0000-0000-0000-000000000010"}'
```

- Response có header `X-Correlation-Id: test-123`.
- `CorrelationId:test-123` xuất hiện ở cả 2 service:

```
Order API  POST /api/orders -> ...
User API   GET /api/users/... -> 200          (Refit)
Order API  Published OrderCreated message ... (sau tối đa khoảng 5 giây)
User API   Handled OrderCreated for order ... (consumer)
```

- Message trong DLQ vẫn giữ property `correlation_id`: lấy mã đó tìm trong log là ra lỗi và request gốc.

5. Chú ý

- DB cũ cần thêm cột `correlation_id`: chạy lại `make db-up`, schema.sql tự thêm, không mất data.
- Header từ client chỉ được nhận nếu dài tối đa 64 ký tự và gồm chữ, số, `-`, `_`, `.`. Không hợp lệ thì tạo mã mới, để tránh chèn nội dung lạ vào log.
- Message cũ hoặc publish tay từ giao diện RabbitMQ có thể không có mã.
- Publish lỗi thì dòng log `Publish outbox messages failed` chưa có mã, vì nó được ghi ở `ExecuteAsync`, ngoài scope của từng message.

## 5. Hangfire (background job)

```
Program.cs ──AddOrUpdate (đặt lịch)──► SQL Server "JobManagement" ◄──lấy job── Hangfire Server ──► CancelExpiredOrdersJob
                                                  ▲
                                                  │ đọc trạng thái, trigger
                                        Dashboard /hangfire
```

Job đang có: `CancelExpiredOrdersJob` chạy đầu mỗi giờ, yêu cầu Order service huỷ các đơn `pending` quá 24 giờ (luồng đầy đủ ở mục 6).

### 1. Khái niệm cơ bản

- Hangfire là thư viện .NET để chạy việc ngầm: việc không cần user chờ, hoặc việc phải tự chạy theo lịch.
- Job được lưu trong DB, nên app restart không mất.

| Khái niệm | Ví dụ văn phòng                    | Trong project                             |
| --------- | ---------------------------------- | ----------------------------------------- |
| Job       | Một việc cần làm                   | `CancelExpiredOrdersJob`                  |
| Client    | Người ghi việc vào sổ              | `IRecurringJobManager` trong `Program.cs` |
| Storage   | Cuốn sổ giao việc                  | Database `JobManagement`                  |
| Server    | Người đọc sổ và làm việc           | `AddHangfireServer()`                     |
| Dashboard | Bảng theo dõi việc đã xong, bị lỗi | `/hangfire`                               |

Các loại job hay dùng:

| Loại            | Khi nào chạy             | Cách gọi                         |
| --------------- | ------------------------ | -------------------------------- |
| Fire-and-forget | Ngay, 1 lần              | `BackgroundJob.Enqueue(...)`     |
| Delayed         | Sau một khoảng, 1 lần    | `BackgroundJob.Schedule(...)`    |
| Recurring       | Lặp lại theo lịch (cron) | `recurringJobs.AddOrUpdate(...)` |

So với các cách chạy ngầm khác trong project:

|                     | Dùng khi                                                 | Retry, lịch sử, dashboard |
| ------------------- | -------------------------------------------------------- | ------------------------- |
| `BackgroundService` | Vòng lặp chạy liên tục (`OutboxPublisher`, consumer)     | Tự viết                   |
| Hangfire            | Chạy theo lịch hoặc hẹn giờ                              | Có sẵn                    |
| RabbitMQ            | Chuyển message sang service khác, không phải để đặt lịch | Retry/DLQ tự cấu hình     |

### 2. Setup

1. Package

```bash
dotnet add package Hangfire.AspNetCore
dotnet add package Hangfire.SqlServer
dotnet add package Microsoft.Data.SqlClient
dotnet add package Newtonsoft.Json
```

`Newtonsoft.Json` được thêm trực tiếp để thay bản 11.0.1 mà Hangfire kéo theo, bản đó có lỗ hổng bảo mật (cảnh báo `NU1903`).

2. Database

- Hangfire tự tạo bảng, nhưng database phải có trước: container `job_db_init` chạy `data/job_management/schema.sql` để tạo.
- `JobManagement` là database riêng, nhưng nằm chung SQL Server với Order (`order_management_db`) để đỡ tốn RAM.
- Đổi tên database bằng `JOB_DB_NAME` trong `.env`, không có thì mặc định là `JobManagement`.

### 3. Triển khai

Job là class bình thường, inject được service qua constructor:

```csharp
public class CancelExpiredOrdersJob(IMessagePublisher publisher, ILogger<CancelExpiredOrdersJob> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        var message = new CancelExpiredOrdersMessage(DateTime.UtcNow.AddHours(-ExpirationHours));
        await publisher.PublishAsync("orders.cancel-expired", message, correlationId, ct);
    }
}
```

Program.cs:

```csharp
builder.Services.AddHangfire(config => config
    ...
    .UseSqlServerStorage(connectionString)); // nơi lưu job
builder.Services.AddHangfireServer();        // chạy job, thiếu dòng này thì job chỉ nằm chờ

app.UseHangfireDashboard("/hangfire", dashboardOptions);

// "cancel-expired-orders" là ID: restart app chỉ cập nhật lịch, không tạo job trùng
// CancellationToken.None chỉ để giữ chỗ, lúc chạy Hangfire truyền token thật vào
recurringJobs.AddOrUpdate<CancelExpiredOrdersJob>("cancel-expired-orders", job => job.RunAsync(CancellationToken.None), Cron.Hourly());
```

Một số lịch hay dùng:

| Code              | Cron         | Ý nghĩa                           |
| ----------------- | ------------ | --------------------------------- |
| `Cron.Minutely()` | `* * * * *`  | Mỗi phút                          |
| `Cron.Hourly()`   | `0 * * * *`  | Đầu mỗi giờ                       |
| `Cron.Daily(17)`  | `0 17 * * *` | 17:00 UTC, tức 00:00 giờ Việt Nam |

### 4. Chạy và kiểm tra

| Cách chạy    | Dashboard                      |
| ------------ | ------------------------------ |
| `make up`    | http://localhost:8083/hangfire |
| `make local` | http://localhost:5090/hangfire |

Chỉ chạy Job service (DB đã bật bằng `make db-up`, đã chạy `make secrets`): `make run-job`.

- Chạy job ngay: Recurring Jobs -> chọn `cancel-expired-orders` -> Trigger now. Log của Order service có dòng `Cancelled ... orders created before ...`.
- Xem lịch sử: Jobs -> Succeeded.
- Thử retry: `docker stop rabbitmq`, trigger job rồi xem tab Retries. Chạy `docker start rabbitmq`, job tự chạy lại thành công.

### 5. Chú ý

- Job có thể chạy nhiều hơn 1 lần (app chết giữa chừng, retry), nên phải idempotent giống consumer.
- Job ném exception thì Hangfire tự chạy lại, mặc định tối đa 10 lần với thời gian chờ tăng dần. Đừng `catch` rồi bỏ qua lỗi, vì Hangfire sẽ coi là thành công.
- Cron mặc định tính theo UTC, không phải giờ Việt Nam.
- Lần chạy trước chưa xong mà đã đến lịch thì hai lần có thể chạy song song. Không muốn vậy thì dùng `[DisableConcurrentExecution]`.
- Xóa dòng `AddOrUpdate` không xóa job, vì lịch vẫn nằm trong DB. Phải xóa trên dashboard hoặc gọi `recurringJobs.RemoveIfExists("<job id>")`.
- Dashboard cho phép chạy và xóa job. Ở Development không cần đăng nhập, nên port 8083 chỉ mở cho `127.0.0.1`. Môi trường khác giữ mặc định của Hangfire: chỉ cho truy cập từ localhost.
- Lỗi `address already in use` khi chạy `make local`: thường do một bản khác đang chạy. Tìm bằng `ss -ltnp | grep 5090` rồi tắt bản cũ.

### 6. Luồng huỷ đơn quá hạn

```
CancelExpiredOrdersJob (Job service, đầu mỗi giờ)
        │ publish, routing key: orders.cancel-expired
        ▼
exchange "jobs" (topic) ──► queue "order-service.cancel-expired-orders"
                                    │ consume                  │ (lỗi 5 lần hoặc JSON hỏng)
                                    ▼                          ▼
                CancelExpiredOrdersConsumer (Order service)    ...dead-letter
                                    │
                                    ▼
                CancelExpiredOrders: đổi status sang cancelled, hoàn stock
```

1. Thiết kế

- Job chỉ gửi message, không động trực tiếp vào DB của Order service.
- Không cần outbox: job đã lưu trong DB, publish lỗi thì Hangfire chạy lại job.
- Không cần bảng `ProcessedMessages`: message trùng thì lần sau không còn đơn `pending` quá hạn để huỷ, nên `stock` không bị hoàn 2 lần.
- Mỗi đơn một transaction: giữ khoá ngắn, một đơn lỗi không làm rollback các đơn đã huỷ trước đó.

2. Khoá

- `GetForUpdateAsync` khoá dòng `Orders`, rồi kiểm tra lại status trước khi huỷ.
- Các API thêm/sửa/xoá order detail cũng dùng `GetForUpdateAsync`. Nếu chỉ đọc thường, đơn có thể bị huỷ ngay sau khi API đọc thấy `pending`: hàng được thêm vào đơn đã huỷ và `stock` bị trừ mất.

3. Kiểm tra

Lùi ngày tạo của một đơn `pending` trong DB Order, trigger job, đơn chuyển sang `cancelled` và `stock` được cộng lại:

```sql
UPDATE Orders SET created_at = DATEADD(day, -2, SYSUTCDATETIME()) WHERE id = '<order id>'
```

Lần theo log: copy `CorrelationId` trong log của Job service, tìm trong log của Order service.

4. Chú ý

- Seed data có 6 đơn `pending` từ lâu, nên lần chạy đầu tiên sẽ huỷ cả 6 đơn này.
- `order_count` bên User chưa giảm khi đơn bị huỷ, vì chưa có event `OrderCancelled`.
