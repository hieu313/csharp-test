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
}
