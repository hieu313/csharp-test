using FluentValidation;
using MediatR;
using OrderManagement.Dtos;
using OrderManagement.Exceptions;
using OrderManagement.Repositories;

namespace OrderManagementAPI.Features;

public static class GetOrderDetailById
{
    public sealed record Query(Guid Id) : IRequest<OrderDetailResponseDto>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }

    public sealed class Handler(IOrderDetailRepository details) : IRequestHandler<Query, OrderDetailResponseDto>
    {
        public async Task<OrderDetailResponseDto> Handle(Query request, CancellationToken ct)
            => await details.GetDtoByIdAsync(request.Id, ct)
               ?? throw new AppException(ErrorCodes.OrderDetail.NotFound, $"Order detail '{request.Id}' not found");
    }
}
