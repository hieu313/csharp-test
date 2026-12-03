namespace OrderManagement.Dtos;

public class CreateOrderRequest
{
    public Guid? CustomerId { get; init; }
}

public record OrderResponseDto(
    Guid Id,
    Guid CustomerId,
    string Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime UpdatedAt
);
