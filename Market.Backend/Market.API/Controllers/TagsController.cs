using Market.Application.Modules.Catalog.Tags.Commands.Create;
using Market.Application.Modules.Catalog.Tags.Commands.Delete;
using Market.Application.Modules.Catalog.Tags.Commands.Update;
using Market.Application.Modules.Catalog.Tags.Queries.GetById;
using Market.Application.Modules.Catalog.Tags.Queries.List;
using Market.Shared.Constants;

namespace Market.API.Controllers;

[ApiController]
[Route("[controller]")]
public class TagsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task<ActionResult<int>> Create(CreateTagCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task Update(int id, UpdateTagCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task Delete(int id, CancellationToken ct)
    {
        await sender.Send(new DeleteTagCommand { Id = id }, ct);
        // no return -> 204 No Content
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task<GetTagByIdQueryDto> GetById(int id, CancellationToken ct)
    {
        var tag = await sender.Send(new GetTagByIdQuery { Id = id }, ct);
        return tag; // if NotFoundException -> 404 via middleware
    }

    // Public catalog: anonymous visitors use tags as a product filter.
    [HttpGet]
    [AllowAnonymous]
    public async Task<PageResult<ListTagsQueryDto>> List([FromQuery] ListTagsQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }
}