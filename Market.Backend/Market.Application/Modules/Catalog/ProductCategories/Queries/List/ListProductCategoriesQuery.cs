namespace Market.Application.Modules.Catalog.ProductCategories.Queries.List;

public sealed class ListProductCategoriesQuery : BasePagedQuery<ListProductCategoriesQueryDto>
{
    public string? Search { get; init; }
    public bool? OnlyEnabled { get; init; }

    /// <summary>true = only main categories (without a parent). (optional)</summary>
    public bool? OnlyRoot { get; init; }

    /// <summary>Only subcategories of this main category. (optional)</summary>
    public int? ParentCategoryId { get; init; }
}
