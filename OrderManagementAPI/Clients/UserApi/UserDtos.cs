namespace OrderManagementAPI.Clients.UserApi;

public record UserResponseDto(
    Guid Id,
    string Name,
    string Email
);
