namespace Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;

/// <summary>
/// Calculates prices and discounts of a B2B request without saving anything.
/// </summary>
public sealed class PreviewB2BQuoteQuery : IRequest<PreviewB2BQuoteQueryDto>
{
    public List<PreviewB2BQuoteQueryItem> Items { get; set; } = [];
}

public sealed class PreviewB2BQuoteQueryItem
{
    public int ProductId { get; set; }

    /// <summary>Chosen option. Required when the product has options, otherwise null.</summary>
    public int? VariantId { get; set; }

    public int Quantity { get; set; }
}
