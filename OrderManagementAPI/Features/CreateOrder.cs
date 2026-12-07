using System.Net;
using System.Text.Json;
using FluentValidation;
using MediatR;
using OrderManagement;
using OrderManagement.Dtos;
using OrderManagement.Exceptions;
using OrderManagement.Repositories;
using OrderManagementAPI.Clients.UserApi;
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
        IOutboxMessageRepository outbox,
        IUnitOfWork uow,
        IHttpContextAccessor httpContextAccessor,
        ILogger<Handler> logger) : IRequestHandler<Command, OrderResponseDto>
    {
        public async Task<OrderResponseDto> Handle(Command request, CancellationToken ct)
        {
            await EnsureCustomerExistsAsync(request.CustomerId, ct);
            var order = new Order(request.CustomerId);
            orders.Add(order);

            var messageId = Guid.NewGuid();
            var message = new OrderCreated(messageId, order.Id, order.CustomerId, order.CreatedAt);
            var correlationId = httpContextAccessor.HttpContext?.TraceIdentifier;
            outbox.Add(new OutboxMessage(messageId, nameof(OrderCreated), "order.created", JsonSerializer.Serialize(message), correlationId));

            await uow.SaveChangesAsync(ct);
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
