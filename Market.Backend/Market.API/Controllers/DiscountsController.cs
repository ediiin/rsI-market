using Market.Application.Modules.Catalog.Discounts.Commands.Create;
using Market.Application.Modules.Catalog.Discounts.Commands.Delete;
using Market.Application.Modules.Catalog.Discounts.Commands.Update;
using Market.Application.Modules.Catalog.Discounts.Queries.GetById;
using Market.Application.Modules.Catalog.Discounts.Queries.List;
using Market.Shared.Constants;

namespace Market.API.Controllers;

/// <summary>
/// Administration of discounts. Only the administrator has access.
/// </summary>
[ApiController]
[Route("[controller]")]
[Authorize(Policy = PolicyNames.Admin)]
public class DiscountsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<int>> Create(CreateDiscountCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    public async Task Update(int id, UpdateDiscountCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}")]
    public async Task Delete(int id, CancellationToken ct)
    {
        await sender.Send(new DeleteDiscountCommand { Id = id }, ct);
        // no return -> 204 No Content
    }

    [HttpGet("{id:int}")]
    public async Task<GetDiscountByIdQueryDto> GetById(int id, CancellationToken ct)
    {
        var discount = await sender.Send(new GetDiscountByIdQuery { Id = id }, ct);
        return discount; // if NotFoundException -> 404 via middleware
    }

    [HttpGet]
    public async Task<PageResult<ListDiscountsQueryDto>> List([FromQuery] ListDiscountsQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }
}