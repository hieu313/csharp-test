using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Dtos;
using OrderManagementAPI.Features;

namespace OrderManagement.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        var created = await mediator.Send(new CreateOrder.Command(request.CustomerId ?? Guid.Empty), ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
