namespace Market.Application.Modules.Sales.Carts.Queries.Get;

public sealed class GetCartQueryDto
{
    public required List<GetCartQueryDtoItem> Items { get; init; }

    /// <summary>Saved for later: not part of <see cref="TotalAmount"/> and not ordered.</summary>
    public required List<GetCartQueryDtoItem> SavedItems { get; init; }

    /// <summary>Total of the available items in the cart after the discounts, without delivery.</summary>
    public required decimal TotalAmount { get; init; }
}

public sealed class GetCartQueryDtoItem
{
    public required int Id { get; init; }
    public required int ProductId { get; init; }
    public required string ProductName { get; init; }
    public required string? ImageUrl { get; init; }
    public required int? VariantId { get; init; }
    public required string? VariantName { get; init; }
    public required int Quantity { get; init; }
    public required bool IsSavedForLater { get; init; }

    /// <summary>Current regular price of the product or the option.</summary>
    public required decimal UnitPrice { get; init; }

    /// <summary>As a fraction: 0.10 = 10 %. Null = no discount.</summary>
    public required decimal? DiscountPercent { get; init; }

    /// <summary>Current stock of the product or the option.</summary>
    public required int AvailableStock { get; init; }

    /// <summary>False when the product or option cannot be ordered now, or there are fewer pieces than <see cref="Quantity"/>.</summary>
    public required bool IsAvailable { get; init; }

    /// <summary>Quantity × price after the discount, rounded the same way as in an order.</summary>
    public decimal Total { get; set; }
}
