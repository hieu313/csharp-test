using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OrderManagement.Dtos;

namespace OrderManagement.Repositories;

public interface IOrderRepository
{
    Task<bool> ExistsAsync(Guid id, CancellationToken ct = default);
    Task<Order?> GetForUpdateAsync(Guid id, CancellationToken ct = default);
    Task<List<Guid>> GetExpiredPendingIdsAsync(DateTime expiredBefore, CancellationToken ct = default);
    Task<OrderResponseDto?> GetDtoByIdAsync(Guid id, CancellationToken ct = default);
    Task<(IReadOnlyList<OrderResponseDto> Items, int Total)> GetPagedDtosAsync(
        Guid? customerId, int page, int limit, CancellationToken ct = default);
    void Add(Order order);
    Task RecalculateTotalAsync(Guid orderId, CancellationToken ct = default);
}

public class OrderRepository : IOrderRepository
{
    private readonly AppDbContext _db;
    public OrderRepository(AppDbContext db) => _db = db;

    // AnyAsync → SELECT CASE WHEN EXISTS(...): dừng ngay khi thấy 1 dòng, nhanh hơn Count > 0
    public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default)
        => _db.Orders.AnyAsync(o => o.Id == id, ct);

    public Task<Order?> GetForUpdateAsync(Guid id, CancellationToken ct = default)
        => _db.Orders
            .FromSqlInterpolated($"SELECT * FROM Orders WITH (UPDLOCK, ROWLOCK) WHERE id = {id}")
            .FirstOrDefaultAsync(ct);

    public Task<List<Guid>> GetExpiredPendingIdsAsync(DateTime expiredBefore, CancellationToken ct = default)
        => _db.Orders
            .Where(o => o.Status == OrderStatus.Pending && o.CreatedAt < expiredBefore)
            .OrderBy(o => o.CreatedAt)
            .Select(o => o.Id)
            .ToListAsync(ct);

    // Status lưu dạng enum, trả về chữ thường giống trong DB
    private static readonly Expression<Func<Order, OrderResponseDto>> ToDto =
        o => new OrderResponseDto(o.Id, o.CustomerId, o.Status.ToString().ToLower(), o.TotalAmount, o.CreatedAt, o.UpdatedAt);

    public Task<OrderResponseDto?> GetDtoByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Orders.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync(ct);

    public async Task<(IReadOnlyList<OrderResponseDto> Items, int Total)> GetPagedDtosAsync(
        Guid? customerId, int page, int limit, CancellationToken ct = default)
    {
        var query = _db.Orders.AsNoTracking();

        if (customerId.HasValue)
            query = query.Where(o => o.CustomerId == customerId.Value);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Skip((page - 1) * limit)
            .Take(limit)
            .Select(ToDto)
            .ToListAsync(ct);

        return (items, total);
    }

    public void Add(Order order) => _db.Orders.Add(order);

    // Tính lại từ đầu thay vì cộng/trừ dồn → không bao giờ lệch.
    // EF sinh COALESCE(SUM(...), 0) → order không còn detail thì total = 0.
    public Task RecalculateTotalAsync(Guid orderId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return _db.Orders
            .Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.TotalAmount,
                    o => _db.OrderDetails.Where(d => d.OrderId == o.Id).Sum(d => d.Subtotal))
                .SetProperty(o => o.UpdatedAt, now), ct);
    }
}
