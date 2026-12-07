namespace OrderManagementAPI.Messaging;

public sealed record CancelExpiredOrdersMessage(DateTime ExpiredBefore);
