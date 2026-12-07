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
