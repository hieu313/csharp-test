namespace OrderManagement.Exceptions;

public class AppException : Exception
{
    public int StatusCode { get; }
    public int Code       { get; }
    public object? Errors { get; init; }

    public AppException(int statusCode, int code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code       = code;
    }
}

public class NotFoundException(int code, string message)
    : AppException(StatusCodes.Status404NotFound, code, message);

public class BadRequestException(int code, string message)
    : AppException(StatusCodes.Status400BadRequest, code, message);

public class ConflictException(int code, string message)
    : AppException(StatusCodes.Status409Conflict, code, message);
