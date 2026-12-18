namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Offer;

/// <summary>
/// An employee answers the request with an offer: how many pieces and which discount for every item.
/// </summary>
public sealed class OfferB2BQuoteCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>How many days the company has to accept the offer.</summary>
    public int ValidDays { get; set; }

    /// <summary>Message for the company. (optional)</summary>
    public string? Note { get; set; }

    /// <summary>Every item of the request, exactly once.</summary>
    public List<OfferB2BQuoteCommandItem> Items { get; set; } = [];
}

public sealed class OfferB2BQuoteCommandItem
{
    /// <summary>ID of the quote item (not of the product).</summary>
    public int ItemId { get; set; }

    /// <summary>0 = this item is not offered.</summary>
    public int OfferedQuantity { get; set; }

    /// <summary>As a fraction: 0.12 = 12 %.</summary>
    public decimal DiscountPercent { get; set; }
}
