namespace Market.Application.Modules.Catalog.Favorites.Queries.List;

public sealed class ListFavoritesQueryDto
{
    public required int ProductId { get; init; }
    public required string Name { get; init; }
    public required decimal Price { get; init; }
    public required int StockQuantity { get; init; }
    public required string CategoryName { get; init; }
    public required string? ImageUrl { get; init; }
    public required ProductCondition Condition { get; init; }

    /// <summary>When the user added the product to favorites (UTC).</summary>
    public required DateTime FavoritedAt { get; init; }
}
