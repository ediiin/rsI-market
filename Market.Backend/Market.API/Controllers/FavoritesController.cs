using Market.Application.Modules.Catalog.Favorites.Commands.Add;
using Market.Application.Modules.Catalog.Favorites.Commands.Remove;
using Market.Application.Modules.Catalog.Favorites.Queries.List;

namespace Market.API.Controllers;

/// <summary>
/// Favorite products of the logged-in user (the fallback policy requires a login).
/// </summary>
[ApiController]
[Route("[controller]")]
public class FavoritesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<PageResult<ListFavoritesQueryDto>> List([FromQuery] ListFavoritesQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    /// <summary>
    /// Adds the product to favorites. PUT because repeating the same request changes nothing.
    /// </summary>
    [HttpPut("{productId:int}")]
    public async Task Add(int productId, CancellationToken ct)
    {
        await sender.Send(new AddFavoriteCommand { ProductId = productId }, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{productId:int}")]
    public async Task Remove(int productId, CancellationToken ct)
    {
        await sender.Send(new RemoveFavoriteCommand { ProductId = productId }, ct);
        // no return -> 204 No Content
    }
}
