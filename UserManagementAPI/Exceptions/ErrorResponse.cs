using System.Text.Json.Serialization;

namespace UserManagementAPI.Exceptions;

// Format lỗi duy nhất của API: AppExceptionHandler, lỗi binding (InvalidModelStateResponseFactory)... đều trả về kiểu này.
public record ErrorResponse(
    int Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Errors = null)
{
    public string? CorrelationId { get; init; }
}
