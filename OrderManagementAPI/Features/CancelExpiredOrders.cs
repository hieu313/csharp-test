using MediatR;
using OrderManagement;
using OrderManagement.Repositories;

namespace OrderManagementAPI.Features;

public static class CancelExpiredOrders
{
    public sealed record Command(DateTime ExpiredBefore) : IRequest<int>;

    public sealed class Handler(
        IOrderRepository orders,
        IOrderDetailRepository details,
        IProductRepository products,
        IUnitOfWork uow) : IRequestHandler<Command, int>
    {
        public async Task<int> Handle(Command request, CancellationToken ct)
        {
            var orderIds = await orders.GetExpiredPendingIdsAsync(request.ExpiredBefore, ct);
            var cancelledCount = 0;

            foreach (var orderId in orderIds)
            {
                if (await CancelOrderAsync(orderId, ct))
                    cancelledCount++;
            }

            return cancelledCount;
        }

        private async Task<bool> CancelOrderAsync(Guid orderId, CancellationToken ct)
        {
            await using var tx = await uow.BeginTransactionAsync(ct);

            var order = await orders.GetForUpdateAsync(orderId, ct);
            if (order == null || order.Status != OrderStatus.Pending)
                return false;

            var items = await details.GetDtosByOrderIdAsync(orderId, ct);
            var productIds = items.Select(i => i.ProductId).Distinct().ToList();
            await products.GetByIdsForUpdateAsync(productIds, ct);

            foreach (var item in items)
                await products.IncreaseStockAsync(item.ProductId, item.Quantity, ct);

            order.Cancel();
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
    }
}
