namespace Market.Application.Modules.Catalog.Products.Queries.Suggestions;

/// <summary>
/// Suggestions under the shop's search box while the customer types (predictive search).
/// </summary>
public sealed class ListProductSuggestionsQuery : IRequest<List<ListProductSuggestionsQueryDto>>
{
    /// <summary>What the customer has typed so far, e.g. "sams".</summary>
    public string Term { get; init; } = string.Empty;
}
