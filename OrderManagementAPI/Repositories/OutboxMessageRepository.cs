using Microsoft.EntityFrameworkCore;

namespace OrderManagement.Repositories;

public interface IOutboxMessageRepository
{
    Task<List<OutboxMessage>> GetPendingAsync(int limit, CancellationToken ct = default);
    void Add(OutboxMessage message);
}

public class OutboxMessageRepository(AppDbContext db) : IOutboxMessageRepository
{
    public Task<List<OutboxMessage>> GetPendingAsync(int limit, CancellationToken ct = default)
        => db.OutboxMessages
            .Where(m => m.ProcessedAt == null)
            .OrderBy(m => m.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

    public void Add(OutboxMessage message) => db.OutboxMessages.Add(message);
}
