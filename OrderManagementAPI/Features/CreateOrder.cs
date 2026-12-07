using System.Net;
using FluentValidation;
using MediatR;
using OrderManagement;
using OrderManagement.Dtos;
using OrderManagement.Exceptions;
using OrderManagement.Repositories;
using OrderManagementAPI.Clients.UserApi;
using OrderManagementAPI.Messaging;
using OrderManagementAPI.Messaging.Events;
using Refit;

namespace OrderManagementAPI.Features;

public static class CreateOrder
{
    public sealed record Command(Guid CustomerId) : IRequest<OrderResponseDto>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.CustomerId).NotEmpty();
        }
    }

    public sealed class Handler(
        IUserApi userApi,
        IOrderRepository orders,
        IUnitOfWork uow,
        ILogger<Handler> logger,
        IEventPublisher publisher) : IRequestHandler<Command, OrderResponseDto>
    {
        public async Task<OrderResponseDto> Handle(Command request, CancellationToken ct)
        {
            await EnsureCustomerExistsAsync(request.CustomerId, ct);
            var order = new Order(request.CustomerId);
            orders.Add(order);
            await uow.SaveChangesAsync(ct);
            try
            {
                var messageId = Guid.NewGuid();
                await publisher.PublishAsync("order.created",
                    new OrderCreated(messageId, order.Id, order.CustomerId, order.CreatedAt),
                    messageId, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Đơn đã lưu, nên KHÔNG trả lỗi cho client
                logger.LogError(ex, "Publish OrderCreated failed for order {OrderId}", order.Id);
            }
            return (await orders.GetDtoByIdAsync(order.Id, ct))!;
        }

        private async Task EnsureCustomerExistsAsync(Guid customerId, CancellationToken ct)
        {
            try
            {
                await userApi.GetUserByIdAsync(customerId, ct);
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new AppException(ErrorCodes.Customer.NotFound, $"Customer '{customerId}' not found");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Call UserApi failed for customer {CustomerId}", customerId);
                throw new AppException(ErrorCodes.Common.UpstreamUnavailable, "User service unavailable");
            }
        }
    }
}
