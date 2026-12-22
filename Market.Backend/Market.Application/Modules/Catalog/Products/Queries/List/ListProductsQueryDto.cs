namespace Market.Application.Modules.Catalog.Products.Queries.List;

public sealed class ListProductsQueryDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string? Description { get; set; }
    public required decimal Price { get; set; }

    /// <summary>Biggest discount that applies now, as a fraction (0.15 = 15 %), or null without a discount.</summary>
    public required decimal? DiscountPercent { get; init; }

    /// <summary>
    /// Price after the discount; equal to <see cref="Price"/> without one. Rounded the same way as in orders.
    /// </summary>
    public decimal FinalPrice => Price - Math.Round(Price * (DiscountPercent ?? 0m), 2, MidpointRounding.AwayFromZero);

    public required int StockQuantity { get; set; }

    /// <summary>
    /// True for a new product with as many pieces as the threshold in the shop settings, or fewer.
    /// Always false for a used product, because it is normally a single piece.
    /// </summary>
    public required bool IsLowStock { get; init; }
    public required string CategoryName { get; set; } //<-- treba poboljsati
    public required bool IsEnabled { get; init; }

    /// <summary>Relative image URL (e.g. <c>/uploads/products/{guid}.webp</c>) or null.</summary>
    public required string? ImageUrl { get; init; }

    public required string? Brand { get; init; }
    public required string Sku { get; init; }
    public required ProductCondition Condition { get; init; }
    public required int? ConditionGrade { get; init; }
    public required ProductPlatform? Platform { get; init; }
    public required int WarrantyMonths { get; init; }

    /// <summary>Average rating (1-5, not rounded) or null when there are no reviews.</summary>
    public required double? AverageRating { get; init; }
    public required int ReviewCount { get; init; }

    /// <summary>True when the product is in the favorites of the logged-in user (always false for a visitor).</summary>
    public required bool IsFavorite { get; init; }
}
