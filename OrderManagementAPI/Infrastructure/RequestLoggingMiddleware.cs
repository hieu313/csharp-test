using System.Diagnostics;

namespace OrderManagementAPI.Infrastructure;

public class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    private static readonly PathString[] IgnoredPaths = ["/health"];

    public async Task InvokeAsync(HttpContext context)
    {
        if (IgnoredPaths.Any(p => context.Request.Path.StartsWithSegments(p)))
        {
            await next(context);
            return;
        }

        var start = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            // finally: nếu exception vẫn lọt ra ngoài (ExceptionHandler không xử lý được), request vẫn được log.
            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var statusCode = context.Response.StatusCode;

            var level = statusCode switch
            {
                >= 500 => LogLevel.Error,
                >= 400 => LogLevel.Warning,
                _ => LogLevel.Information
            };

            // Structured logging: dùng template + tham số, KHÔNG dùng $"..."
            // -> sink (Seq, Elastic...) lưu được Method/Path/StatusCode thành field riêng để lọc, query.
            logger.Log(level, "{Method} {Path} -> {StatusCode} in {ElapsedMs:0.0}ms",
                context.Request.Method, context.Request.Path.Value, statusCode, elapsedMs);
        }
    }
}
