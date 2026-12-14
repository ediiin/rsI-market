namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Queries.List;

public sealed class ListProductVariantAttributesQueryDto
{
    public required string Name { get; init; }
    public required string Value { get; init; }
}
