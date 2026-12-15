namespace Market.Application.Modules.Catalog.Favorites.Queries.List;

public sealed class ListFavoritesQueryDto
{
    public required int ProductId { get; init; }
    public required string Name { get; init; }
    public required decimal Price { get; init; }

    /// <summary>Biggest discount that applies now, as a fraction (0.15 = 15 %), or null without a discount.</summary>
    public required decimal? DiscountPercent { get; init; }

    /// <summary>
    /// Price after the discount; equal to <see cref="Price"/> without one. Rounded the same way as in orders.
    /// </summary>
    public decimal FinalPrice => Price - Math.Round(Price * (DiscountPercent ?? 0m), 2, MidpointRounding.AwayFromZero);

    public required int StockQuantity { get; init; }
    public required string CategoryName { get; init; }
    public required string? ImageUrl { get; init; }
    public required ProductCondition Condition { get; init; }

    /// <summary>When the user added the product to favorites (UTC).</summary>
    public required DateTime FavoritedAt { get; init; }
}
