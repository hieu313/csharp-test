namespace JobService.Messaging;

public sealed record CancelExpiredOrdersMessage(DateTime ExpiredBefore);
