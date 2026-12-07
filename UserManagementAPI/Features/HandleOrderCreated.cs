using MediatR;
using UserManagementAPI.Models;
using UserManagementAPI.Repositories;

namespace UserManagementAPI.Features;

public static class HandleOrderCreated
{
    public sealed record Command(Guid MessageId, Guid CustomerId) : IRequest;

    public sealed class Handler(
        IProcessedMessageRepository processedMessages,
        IUserRepository users,
        IUnitOfWork uow) : IRequestHandler<Command>
    {
        public async Task Handle(Command request, CancellationToken ct)
        {
            if (await processedMessages.ExistsAsync(request.MessageId, ct))
                return;

            await using var tx = await uow.BeginTransactionAsync(ct);

            processedMessages.Add(new ProcessedMessage(request.MessageId));
            await uow.SaveChangesAsync(ct);
            await users.IncreaseOrderCountAsync(request.CustomerId, ct);

            await tx.CommitAsync(ct);
        }
    }
}
