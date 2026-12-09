namespace Market.Application.Modules.Catalog.ProductCategories.Queries.GetById;

public class GetProductCategoryByIdQueryDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required bool IsEnabled { get; init; }

    /// <summary>Null for a main category.</summary>
    public required int? ParentCategoryId { get; init; }

    /// <summary>Name of the main category, or null for a main category.</summary>
    public required string? ParentCategoryName { get; init; }
}
