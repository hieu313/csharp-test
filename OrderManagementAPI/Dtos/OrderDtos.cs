namespace OrderManagement.Dtos;

public class CreateOrderRequest
{
    public Guid? CustomerId { get; init; }
}

public class OrderQuery
{
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 20;
    public Guid? CustomerId { get; set; }
}

public record OrderResponseDto(
    Guid Id,
    Guid CustomerId,
    string Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime UpdatedAt
);
