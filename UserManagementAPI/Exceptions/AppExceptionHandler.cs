using Microsoft.AspNetCore.Diagnostics;

namespace UserManagementAPI.Exceptions;

public class AppExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not AppException appEx)
            return false;

        context.Response.StatusCode = appEx.StatusCode;
        await context.Response.WriteAsJsonAsync(new ErrorResponse(appEx.Code, appEx.Message, appEx.Errors)
        {
            CorrelationId = context.TraceIdentifier
        }, ct);
        return true;
    }
}
