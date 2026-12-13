namespace Market.Application.Modules.Catalog.Favorites.Commands.Add;

/// <summary>
/// Adds a product to the caller's favorites. Repeating the same request changes nothing.
/// </summary>
public sealed class AddFavoriteCommand : IRequest<Unit>
{
    public required int ProductId { get; set; }
}
