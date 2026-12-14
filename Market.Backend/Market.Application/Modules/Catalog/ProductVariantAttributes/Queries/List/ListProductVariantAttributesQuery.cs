namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Queries.List;

/// <summary>
/// Attribute values that exist in the shop, each pair once. The client offers them as product filters.
/// </summary>
public sealed class ListProductVariantAttributesQuery : BasePagedQuery<ListProductVariantAttributesQueryDto>
{
    /// <summary>Only attributes of products in this category; for a main category also its subcategories. (optional)</summary>
    public int? CategoryId { get; init; }
}
