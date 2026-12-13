using Market.Application.Modules.Catalog.ReviewReactions.Commands.Delete;
using Market.Application.Modules.Catalog.ReviewReactions.Commands.Set;
using Market.Application.Modules.Catalog.Reviews.Commands.Create;
using Market.Application.Modules.Catalog.Reviews.Commands.Delete;
using Market.Application.Modules.Catalog.Reviews.Commands.Update;
using Market.Application.Modules.Catalog.Reviews.Queries.List;

namespace Market.API.Controllers;

/// <summary>
/// Product reviews. Everyone can read them; writing needs a login (fallback policy),
/// and the handlers check who the author is.
/// </summary>
[ApiController]
[Route("[controller]")]
public class ReviewsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<PageResult<ListReviewsQueryDto>> List([FromQuery] ListReviewsQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(CreateReviewCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);

        // A single review has no GET endpoint, so Location points to the reviews of the product.
        return CreatedAtAction(nameof(List), new { productId = command.ProductId }, new { id });
    }

    [HttpPut("{id:int}")]
    public async Task Update(int id, UpdateReviewCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}")]
    public async Task Delete(int id, CancellationToken ct)
    {
        await sender.Send(new DeleteReviewCommand { Id = id }, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Sets the caller's like or dislike. PUT because repeating the same request changes nothing.
    /// </summary>
    [HttpPut("{id:int}/reaction")]
    public async Task SetReaction(int id, SetReviewReactionCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.ReviewId = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Removes the caller's reaction. No reaction id is needed: a user has at most one per review.
    /// </summary>
    [HttpDelete("{id:int}/reaction")]
    public async Task DeleteReaction(int id, CancellationToken ct)
    {
        await sender.Send(new DeleteReviewReactionCommand { ReviewId = id }, ct);
        // no return -> 204 No Content
    }
}
