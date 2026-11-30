namespace OrderManagement.Dtos;

public class OrderDetailItemRequest
{
    public Guid? ProductId { get; set; }
    public int? Quantity { get; set; }
    public decimal? Discount { get; set; }
}

public class CreateOrderDetailRequest
{
    public Guid? OrderId { get; init; }
    public Guid? ProductId { get; init; }
    public int? Quantity { get; init; }
    public decimal? Discount { get; init; }
    public string? Notes { get; init; }
}

public class CreateBulkOrderDetailRequest
{
    public Guid? OrderId { get; set; }
    public List<OrderDetailItemRequest>? Items { get; set; }
}

public class UpdateOrderDetailRequest
{
    public int? Quantity { get; set; }
    public decimal? Discount { get; set; }
    public string? Notes { get; set; }
}

public record OrderDetailResponseDto(
  Guid Id,
  Guid OrderId,
  Guid ProductId,
  string ProductName,
  string ProductSku,
  int Quantity,
  decimal UnitPrice,
  decimal Discount,
  decimal Subtotal,
  string? Notes,
  DateTime CreatedAt,
  DateTime UpdatedAt
);

// Lỗi của 1 item trong bulk: index = vị trí trong mảng items (bắt đầu từ 0)
public record BulkItemError(int Index, Guid ProductId, string Error);

public record OrderSummary(int TotalItems, int TotalQuantity, decimal TotalAmount);

public record OrderDetailsByOrderResponse(
    IReadOnlyList<OrderDetailResponseDto> Data,
    OrderSummary Summary);

public record ProductSalesSummary(int TotalOrders, int TotalQuantitySold, decimal TotalRevenue);

public record OrderDetailsByProductResponse(
    IReadOnlyList<OrderDetailResponseDto> Data,
    ProductSalesSummary Summary);
