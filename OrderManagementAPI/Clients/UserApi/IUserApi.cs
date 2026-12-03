using Refit;

namespace OrderManagementAPI.Clients.UserApi;

public interface IUserApi
{
    [Get("/api/users/{id}")]
    Task<UserResponseDto> GetUserByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
