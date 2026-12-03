using Refit;

namespace UserManagementAPI.Clients.OrderApi;

public interface IOrderApi
{
    // GET /api/orders?customerId=...&page=1&limit=20 (tự động map query string từ tên param)
    [Get("/api/orders")]
    Task<PagedResponse<OrderResponseDto>> GetOrdersByCustomerAsync(
        Guid customerId,
        int page = 1,
        int limit = 20,
        CancellationToken cancellationToken = default);
}
