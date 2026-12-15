namespace Market.Application.Modules.Catalog.Products.Queries.GetById;

public class GetProductByIdQueryDto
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
    public required string CategoryName { get; set; } //<-- treba poboljsati
    public required int CategoryId { get; set; } //<-- treba poboljsati
    public required bool IsEnabled { get; init; }

    /// <summary>Relative URL of the main image (e.g. <c>/uploads/products/{guid}.webp</c>) or null.</summary>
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

    /// <summary>Image gallery: main image first, then in the order they were added.</summary>
    public required List<GetProductByIdQueryImageDto> Images { get; init; }

    /// <summary>Technical specifications, in the order they were added.</summary>
    public required List<GetProductByIdQuerySpecificationDto> Specifications { get; init; }

    /// <summary>Options to choose from, in the order they were added. Disabled ones only for the administrator.</summary>
    public required List<GetProductByIdQueryVariantDto> Variants { get; init; }

    /// <summary>Tags of the product, by name.</summary>
    public required List<GetProductByIdQueryTagDto> Tags { get; init; }
}

public class GetProductByIdQueryImageDto
{
    public required int Id { get; init; }
    public required string ImageUrl { get; init; }
    public required bool IsMain { get; init; }
}

public class GetProductByIdQuerySpecificationDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string Value { get; init; }
}

public class GetProductByIdQueryVariantDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string Sku { get; init; }
    public required decimal Price { get; init; }

    /// <summary>Price of this option after the discount of the product.</summary>
    public decimal FinalPrice { get; set; }

    public required bool IsEnabled { get; init; }

    /// <summary>Stock of this option (already included in the product total).</summary>
    public required int StockQuantity { get; init; }

    /// <summary>Attributes of the option (e.g. Boja = Crna), in the order they were added.</summary>
    public required List<GetProductByIdQueryVariantAttributeDto> Attributes { get; init; }
}

public class GetProductByIdQueryVariantAttributeDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string Value { get; init; }
}

public class GetProductByIdQueryTagDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
}
