using FluentValidation;
using MediatR;
using OrderManagement;
using OrderManagement.Exceptions;
using OrderManagement.Repositories;

namespace OrderManagementAPI.Features;

public static class DeleteOrderDetail
{
    public sealed record Command(Guid Id) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }

    public sealed class Handler : IRequestHandler<Command>
    {
        private readonly IOrderDetailRepository _details;
        private readonly IProductRepository _products;
        private readonly IOrderRepository _orders;
        private readonly IUnitOfWork _uow;

        public Handler(
            IOrderDetailRepository details,
            IProductRepository products,
            IOrderRepository orders,
            IUnitOfWork uow)
        {
            _details = details;
            _products = products;
            _orders = orders;
            _uow = uow;
        }

        public async Task Handle(Command request, CancellationToken ct)
        {
            await using var tx = await _uow.BeginTransactionAsync(ct);

            try
            {
                var detail = await _details.GetForUpdateAsync(request.Id, ct)
                    ?? throw new AppException(ErrorCodes.OrderDetail.NotFound, $"Order detail '{request.Id}' not found");

                var order = await _orders.GetForUpdateAsync(detail.OrderId, ct);
                EnsureOrderEditable(order, detail.OrderId);

                var products = await _products.GetByIdsForUpdateAsync([detail.ProductId], ct);
                if (!products.TryGetValue(detail.ProductId, out var product))
                    throw new AppException(ErrorCodes.Product.NotFound, $"Product '{detail.ProductId}' not found");

                product.IncreaseStock(detail.Quantity);

                _details.Remove(detail);
                await _uow.SaveChangesAsync(ct);

                await _orders.RecalculateTotalAsync(detail.OrderId, ct);
                await tx.CommitAsync(ct);
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        }

        private static void EnsureOrderEditable(Order? order, Guid orderId)
        {
            if (order is null)
                throw new AppException(ErrorCodes.Order.NotFound, $"Order '{orderId}' not found");
            if (!order.IsEditable())
                throw new AppException(ErrorCodes.Order.NotEditable, $"Order is {order.Status.ToString().ToLower()}, cannot remove items");
        }
    }
}
