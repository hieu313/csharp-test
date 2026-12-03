using FluentValidation;
using MediatR;
using UserManagementAPI.Clients.OrderApi;
using UserManagementAPI.Exceptions;
using UserManagementAPI.Repositories;

namespace UserManagementAPI.Features;

public static class GetUserOrders
{
    public sealed record Query(Guid UserId, int Page, int Limit) : IRequest<PagedResponse<OrderResponseDto>>;

    // Cùng rule với OrderApi: chặn ở đây để không gọi sang rồi mới nhận 400
    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.Page).GreaterThan(0);
            RuleFor(x => x.Limit).InclusiveBetween(1, 100);
        }
    }

    public sealed class Handler(
        IUserRepository users,
        IOrderApi orderApi,
        ILogger<Handler> logger) : IRequestHandler<Query, PagedResponse<OrderResponseDto>>
    {
        public async Task<PagedResponse<OrderResponseDto>> Handle(Query request, CancellationToken ct)
        {
            if (!await users.ExistsAsync(request.UserId, ct))
                throw new AppException(ErrorCodes.User.NotFound, $"User '{request.UserId}' not found");

            try
            {
                return await orderApi.GetOrdersByCustomerAsync(request.UserId, request.Page, request.Limit, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Call OrderApi failed for user {UserId}", request.UserId);
                throw new AppException(ErrorCodes.Common.UpstreamUnavailable, "Order service unavailable");
            }
        }
    }
}
