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

## 3. Refit & nhiều services gọi lẫn nhau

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
