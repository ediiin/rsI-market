namespace Market.Application.Modules.Catalog.Favorites.Commands.Remove;

/// <summary>
/// Removes a product from the caller's favorites (soft delete).
/// </summary>
public sealed class RemoveFavoriteCommand : IRequest<Unit>
{
    public required int ProductId { get; set; }
}
