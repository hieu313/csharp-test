namespace OrderManagementAPI.Infrastructure;

public class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = GetOrCreate(context);
        context.TraceIdentifier = correlationId;

        // Không set header trực tiếp ở đây: khi có exception, ExceptionHandler gọi Response.Clear() -> xoá luôn header.
        // OnStarting chạy ngay trước khi gửi header về client, sau khi ExceptionHandler đã xử lý xong.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope("CorrelationId:{CorrelationId}", correlationId))
        {
            await next(context);
        }
    }

    private static string GetOrCreate(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();

        if (!string.IsNullOrWhiteSpace(incoming)
            && incoming.Length <= MaxLength
            && incoming.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
        {
            return incoming;
        }

        return Guid.NewGuid().ToString("N");
    }
}
