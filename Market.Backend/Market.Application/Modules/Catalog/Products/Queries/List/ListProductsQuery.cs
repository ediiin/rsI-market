namespace Market.Application.Modules.Catalog.Products.Queries.List;

public sealed class ListProductsQuery : BasePagedQuery<ListProductsQueryDto>
{
    /// <summary>The biggest price the filter accepts. No product in the shop is close to it.</summary>
    public const decimal PriceLimit = 1_000_000m;

    /// <summary>Search by product name (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }

    /// <summary>Only products of this category; for a main category also those of its subcategories. (optional)</summary>
    public int? CategoryId { get; init; }

    /// <summary>Only new or only used products. (optional)</summary>
    public ProductCondition? Condition { get; init; }

    /// <summary>Only products for this platform. (optional)</summary>
    public ProductPlatform? Platform { get; init; }

    /// <summary>Only products that cost this much or more, with the discount included. (optional)</summary>
    public decimal? MinPrice { get; init; }

    /// <summary>Only products that cost this much or less, with the discount included. (optional)</summary>
    public decimal? MaxPrice { get; init; }

    /// <summary>Only products that have all of these tags: <c>?tagIds=1&amp;tagIds=2</c>. (optional)</summary>
    public List<int> TagIds { get; init; } = [];

    /// <summary>
    /// Only products with an option that has this attribute: <c>?attributeName=Boja&amp;attributeValue=Crna</c>.
    /// Name and value are always sent together. (optional)
    /// </summary>
    public string? AttributeName { get; init; }

    /// <summary>Value of the attribute from <see cref="AttributeName"/>. (optional)</summary>
    public string? AttributeValue { get; init; }

    /// <summary>Only new products that are low on stock (see the threshold in the shop settings). Default: false.</summary>
    public bool OnlyLowStock { get; init; }
}
