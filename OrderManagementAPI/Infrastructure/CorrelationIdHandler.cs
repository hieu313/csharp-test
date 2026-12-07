namespace OrderManagementAPI.Infrastructure;

public class CorrelationIdHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var correlationId = httpContextAccessor.HttpContext?.TraceIdentifier;
        if (correlationId != null)
            request.Headers.Add(CorrelationIdMiddleware.HeaderName, correlationId);

        return base.SendAsync(request, ct);
    }
}
