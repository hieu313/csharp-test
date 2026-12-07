namespace OrderManagement;

public class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public string RoutingKey { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public string? CorrelationId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }

    private OutboxMessage() { }

    public OutboxMessage(Guid id, string type, string routingKey, string payload, string? correlationId)
    {
        Id = id;
        Type = type;
        RoutingKey = routingKey;
        Payload = payload;
        CorrelationId = correlationId;
        CreatedAt = DateTime.UtcNow;
    }

    public void MarkAsProcessed() => ProcessedAt = DateTime.UtcNow;
}
