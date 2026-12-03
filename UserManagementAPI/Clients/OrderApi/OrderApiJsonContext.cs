using System.Text.Json;
using System.Text.Json.Serialization;

namespace UserManagementAPI.Clients.OrderApi;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(PagedResponse<OrderResponseDto>))]
internal partial class OrderApiJsonContext : JsonSerializerContext;
