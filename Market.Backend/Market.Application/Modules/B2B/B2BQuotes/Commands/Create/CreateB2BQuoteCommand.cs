namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Create;

/// <summary>
/// A company asks for a quote. Prices and discounts are calculated and stored on the items.
/// </summary>
public sealed class CreateB2BQuoteCommand : IRequest<int>
{
    public string CompanyName { get; set; } = string.Empty;

    /// <summary>JIB, exactly 13 digits.</summary>
    public string CompanyIdNumber { get; set; } = string.Empty;

    public string ContactName { get; set; } = string.Empty;

    public string ContactPhone { get; set; } = string.Empty;

    /// <summary>Message for the shop. (optional)</summary>
    public string? Note { get; set; }

    public List<CreateB2BQuoteCommandItem> Items { get; set; } = [];
}

public sealed class CreateB2BQuoteCommandItem
{
    public int ProductId { get; set; }

    /// <summary>Chosen option. Required when the product has options, otherwise null.</summary>
    public int? VariantId { get; set; }

    public int Quantity { get; set; }
}
