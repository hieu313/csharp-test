namespace OrderManagement;

public enum OrderStatus
{
    Pending,
    Confirmed,
    Completed,
    Cancelled
}

public class Order
{
    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public decimal TotalAmount { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Order() { }

    public Order(Guid customerId)
    {
        Id = Guid.NewGuid();
        CustomerId = customerId;
        Status = OrderStatus.Pending;
        TotalAmount = 0;
        CreatedAt = UpdatedAt = DateTime.UtcNow;
    }

    public bool IsEditable() => Status == OrderStatus.Pending || Status == OrderStatus.Confirmed;
}