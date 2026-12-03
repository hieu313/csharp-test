using FluentValidation;
using MediatR;
using UserManagementAPI.Dtos;
using UserManagementAPI.Exceptions;
using UserManagementAPI.Repositories;

namespace UserManagementAPI.Features;

public static class GetUserById
{
    public sealed record Query(Guid Id) : IRequest<UserResponseDto>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }

    public sealed class Handler(IUserRepository users) : IRequestHandler<Query, UserResponseDto>
    {
        public async Task<UserResponseDto> Handle(Query request, CancellationToken ct)
            => await users.GetDtoByIdAsync(request.Id, ct)
               ?? throw new AppException(ErrorCodes.User.NotFound, $"User '{request.Id}' not found");
    }
}
