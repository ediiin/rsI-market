namespace Market.Application.Modules.Catalog.Products.Queries.Suggestions;

/// <summary>
/// One suggestion. There is no price on purpose: a click opens the product details, where the price with the discount is shown.
/// </summary>
public sealed class ListProductSuggestionsQueryDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string CategoryName { get; init; }
    public required string? ImageUrl { get; init; }
}
