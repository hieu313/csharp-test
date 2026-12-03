using System.Text.Json;
using System.Text.Json.Serialization;

namespace UserManagementAPI.Clients.OrderApi;

/**
 * File này viết tay. Source generator của System.Text.Json sinh nửa còn lại của class partial lúc build.
 * Lý do cần: Refit 17 (AddRefitGeneratedClient) không đọc JSON bằng reflection, mỗi kiểu JSON
 * gửi đi/nhận về phải khai báo [JsonSerializable] ở đây.
 *
 * Thêm route vào IOrderApi:
 *   - Kiểu trả về / [Body] MỚI          -> thêm [JsonSerializable(typeof(KiểuMới))]
 *   - Kiểu đã khai báo                  -> không cần sửa
 *   - IApiResponse<T> / ApiResponse<T>  -> khai báo T
 *   - Chỉ có tham số route/query        -> không cần (không đi qua JSON)
 *   - Task, string, Stream, HttpResponseMessage -> không cần (Refit không đọc JSON)
 *   - Kiểu lồng bên trong (OrderResponseDto, PaginationMeta trong PagedResponse) được sinh kèm,
 *     nhưng method trả thẳng kiểu đó thì nên khai báo riêng.
 *
 * Quên khai báo: build vẫn qua, lỗi lúc chạy ("no type metadata"), bị catch thành 502
 * trong handler -> nhìn giống OrderApi chết, phải đọc log mới thấy.
 *
 * JsonSerializerDefaults.Web: camelCase + không phân biệt hoa/thường, khớp JSON ASP.NET trả về.
 */
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(PagedResponse<OrderResponseDto>))]
internal partial class OrderApiJsonContext : JsonSerializerContext;
