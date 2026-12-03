namespace UserManagementAPI.Clients.OrderApi;

public record OrderResponseDto(
    Guid Id,
    Guid CustomerId,
    string Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record PaginationMeta(int Page, int Limit, int Total, int TotalPages);

public record PagedResponse<T>(IReadOnlyList<T> Data, PaginationMeta Pagination);
