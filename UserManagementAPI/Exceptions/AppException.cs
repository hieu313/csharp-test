namespace UserManagementAPI.Exceptions;

public class AppException(int code, string message) : Exception(message)
{
    public int Code       { get; } = code;
    public int StatusCode { get; } = code / 100;
    public object? Errors { get; init; }
}
