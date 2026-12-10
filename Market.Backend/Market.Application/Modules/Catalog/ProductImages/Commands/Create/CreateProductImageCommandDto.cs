namespace Market.Application.Modules.Catalog.ProductImages.Commands.Create;

public sealed class CreateProductImageCommandDto
{
    public required int Id { get; init; }

    /// <summary>
    /// Relative URL of the stored image, e.g. <c>/uploads/products/{guid}.webp</c>.
    /// </summary>
    public required string ImageUrl { get; init; }

    /// <summary>
    /// True when this is the product's first image, which automatically becomes the main image.
    /// </summary>
    public required bool IsMain { get; init; }
}
