using Market.Application.Modules.Identity.UserAddresses.Commands.Create;
using Market.Application.Modules.Identity.UserAddresses.Commands.Delete;
using Market.Application.Modules.Identity.UserAddresses.Commands.SetDefault;
using Market.Application.Modules.Identity.UserAddresses.Commands.Update;
using Market.Application.Modules.Identity.UserAddresses.Queries.GetById;
using Market.Application.Modules.Identity.UserAddresses.Queries.List;

namespace Market.API.Controllers;

/// <summary>
/// Delivery addresses of the logged-in user (fallback policy: login required).
/// Every action works only with the caller's own addresses.
/// </summary>
[ApiController]
[Route("[controller]")]
public class UserAddressesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<PageResult<ListUserAddressesQueryDto>> List([FromQuery] ListUserAddressesQuery query, CancellationToken ct)
        => await sender.Send(query, ct);

    [HttpGet("{id:int}")]
    public async Task<GetUserAddressByIdQueryDto> GetById(int id, CancellationToken ct)
        => await sender.Send(new GetUserAddressByIdQuery { Id = id }, ct);

    [HttpPost]
    public async Task<ActionResult<int>> Create(CreateUserAddressCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    public async Task Update(int id, UpdateUserAddressCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
    }

    [HttpDelete("{id:int}")]
    public async Task Delete(int id, CancellationToken ct)
        => await sender.Send(new DeleteUserAddressCommand { Id = id }, ct);

    [HttpPut("{id:int}/set-default")]
    public async Task SetDefault(int id, CancellationToken ct)
        => await sender.Send(new SetDefaultUserAddressCommand { Id = id }, ct);
}
