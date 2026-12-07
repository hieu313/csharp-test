namespace OrderManagementAPI.Messaging.Events;

public sealed record OrderCreated(Guid MessageId, Guid OrderId, Guid CustomerId, DateTime CreatedAt);