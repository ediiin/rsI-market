namespace Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;

public sealed class PreviewB2BQuoteQueryDto
{
    public required List<PreviewB2BQuoteQueryDtoItem> Items { get; init; }

    /// <summary>Total of regular prices; the discount step depends on it.</summary>
    public required decimal Subtotal { get; init; }

    /// <summary>B2B discount as a fraction (0.05 or 0.10), or null below the first step.</summary>
    public required decimal? B2BDiscountPercent { get; init; }

    /// <summary>Total after the discounts.</summary>
    public required decimal TotalAmount { get; init; }

    /// <summary>False while the subtotal is below the minimum, then the request cannot be sent.</summary>
    public required bool IsMinimumReached { get; init; }

    /// <summary>The next discount step as a fraction, or null when the biggest one is already reached.</summary>
    public required decimal? NextDiscountPercent { get; init; }

    /// <summary>How much is still missing to the next step, or null when the biggest one is already reached.</summary>
    public required decimal? AmountToNextDiscount { get; init; }
}

public sealed class PreviewB2BQuoteQueryDtoItem
{
    public required int ProductId { get; init; }
    public required string ProductName { get; init; }
    public required int? VariantId { get; init; }
    public required string? VariantName { get; init; }
    public required int Quantity { get; init; }
    public required decimal UnitPrice { get; init; }

    /// <summary>The bigger of the B2B and the catalog discount, as a fraction. Null = no discount.</summary>
    public decimal? DiscountPercent { get; set; }

    public decimal Total { get; set; }
}
