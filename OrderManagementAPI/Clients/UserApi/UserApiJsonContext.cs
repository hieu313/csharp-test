using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrderManagementAPI.Clients.UserApi;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(UserResponseDto))]
internal partial class UserApiJsonContext : JsonSerializerContext;
