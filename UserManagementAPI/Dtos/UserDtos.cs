namespace UserManagementAPI.Dtos;

public record UserResponseDto(
    Guid Id,
    string Name,
    string Email,
    int OrderCount
);
