using Market.Application.Modules.Sales.Carts.Commands.AddItem;
using Market.Application.Modules.Sales.Carts.Commands.RemoveItem;
using Market.Application.Modules.Sales.Carts.Commands.UpdateItem;
using Market.Application.Modules.Sales.Carts.Queries.Get;

namespace Market.API.Controllers;

/// <summary>
/// Cart of the logged-in user (the fallback policy requires a login).
/// </summary>
[ApiController]
[Route("[controller]")]
public class CartController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<GetCartQueryDto> Get(CancellationToken ct)
    {
        return await sender.Send(new GetCartQuery(), ct);
    }

    /// <summary>
    /// Returns 200 and not 201, because the product can already be in the cart and then only its quantity grows.
    /// </summary>
    [HttpPost("items")]
    public async Task<ActionResult> AddItem(AddCartItemCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);

        return Ok(new { id });
    }

    [HttpPut("items/{id:int}")]
    public async Task UpdateItem(int id, UpdateCartItemCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("items/{id:int}")]
    public async Task RemoveItem(int id, CancellationToken ct)
    {
        await sender.Send(new RemoveCartItemCommand { Id = id }, ct);
        // no return -> 204 No Content
    }
}
