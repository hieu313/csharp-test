using MediatR;
using Microsoft.AspNetCore.Mvc;
using UserManagementAPI.Features;

namespace UserManagementAPI.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(IMediator mediator) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetUserById.Query(id), ct));

    [HttpGet("{id:guid}/orders")]
    public async Task<IActionResult> GetOrders(Guid id, [FromQuery] int page = 1, [FromQuery] int limit = 20, CancellationToken ct = default)
        => Ok(await mediator.Send(new GetUserOrders.Query(id, page, limit), ct));
}
