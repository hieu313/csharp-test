using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Dtos;
using OrderManagementAPI.Features;

namespace OrderManagement.Controllers;

[ApiController]
[Route("api/order-details")]
public class OrderDetailsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetList([FromQuery] OrderDetailQuery query, CancellationToken ct)
      => Ok(await mediator.Send(new GetOrderDetailList.Query(query.OrderId, query.ProductId, query.Page, query.Limit), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateOrderDetailRequest request, CancellationToken ct)
    {
        var created = await mediator.Send(new CreateOrderDetail.Command(
            request.OrderId ?? Guid.Empty,
            request.ProductId ?? Guid.Empty,
            request.Quantity ?? 0,
            request.Discount ?? 0,
            request.Notes), ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPost("bulk")]
    public async Task<IActionResult> CreateBulk([FromBody] CreateBulkOrderDetailRequest request, CancellationToken ct)
    {
        var created = await mediator.Send(new CreateBulkOrderDetail.Command(
            request.OrderId ?? Guid.Empty,
            (request.Items ?? []).Select(i => new CreateBulkOrderDetail.Item(
                i.ProductId ?? Guid.Empty,
                i.Quantity ?? 0,
                i.Discount ?? 0,
                null)).ToList()), ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOrderDetailRequest request, CancellationToken ct)
      => Ok(await mediator.Send(new UpdateOrderDetail.Command(
            id,
            request.Quantity,
            request.Discount,
            request.Notes), ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await mediator.Send(new DeleteOrderDetail.Command(id), ct);
        return NoContent();
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetOrderDetailById.Query(id), ct));

    [HttpGet("order/{orderId:guid}")]
    public async Task<IActionResult> GetByOrderId(Guid orderId, CancellationToken ct)
        => Ok(await mediator.Send(new GetOrderDetailsByOrder.Query(orderId), ct));

    [HttpGet("product/{productId:guid}")]
    public async Task<IActionResult> GetByProductId(Guid productId, CancellationToken ct)
        => Ok(await mediator.Send(new GetOrderDetailsByProduct.Query(productId), ct));
}
