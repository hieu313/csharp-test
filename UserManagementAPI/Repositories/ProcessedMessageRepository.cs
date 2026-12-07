using Microsoft.EntityFrameworkCore;
using UserManagementAPI.Data;
using UserManagementAPI.Models;

namespace UserManagementAPI.Repositories;

public interface IProcessedMessageRepository
{
    Task<bool> ExistsAsync(Guid messageId, CancellationToken ct = default);
    void Add(ProcessedMessage message);
}

public class ProcessedMessageRepository(AppDbContext db) : IProcessedMessageRepository
{
    public Task<bool> ExistsAsync(Guid messageId, CancellationToken ct = default)
        => db.ProcessedMessages.AnyAsync(m => m.MessageId == messageId, ct);

    public void Add(ProcessedMessage message) => db.ProcessedMessages.Add(message);
}
