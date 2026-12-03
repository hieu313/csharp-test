using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrderManagementAPI.Clients.UserApi;

// Refit 17 (client sinh sẵn) không đọc JSON bằng reflection: mỗi kiểu request/response
// phải khai báo ở đây để System.Text.Json sinh code serialize lúc build.
// Web defaults: camelCase + không phân biệt hoa/thường, khớp với JSON mà UserApi trả về.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(UserResponseDto))]
internal partial class UserApiJsonContext : JsonSerializerContext;
