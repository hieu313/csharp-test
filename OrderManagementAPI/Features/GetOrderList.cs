using FluentValidation;
using MediatR;
using OrderManagement.Dtos;
using OrderManagement.Repositories;

namespace OrderManagementAPI.Features;

public static class GetOrderList
{
    public sealed record Query(Guid? CustomerId, int Page, int Limit)
        : IRequest<PagedResponse<OrderResponseDto>>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Page).GreaterThan(0);
            RuleFor(x => x.Limit).InclusiveBetween(1, 100);
        }
    }

    public sealed class Handler(IOrderRepository orders) : IRequestHandler<Query, PagedResponse<OrderResponseDto>>
    {
        public async Task<PagedResponse<OrderResponseDto>> Handle(Query request, CancellationToken ct)
        {
            var (items, total) = await orders.GetPagedDtosAsync(request.CustomerId, request.Page, request.Limit, ct);
            var totalPages = (int)Math.Ceiling(total / (double)request.Limit);

            return new PagedResponse<OrderResponseDto>(
                items,
                new PaginationMeta(request.Page, request.Limit, total, totalPages));
        }
    }
}
