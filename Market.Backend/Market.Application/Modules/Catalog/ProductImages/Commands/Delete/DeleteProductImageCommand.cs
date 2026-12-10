namespace Market.Application.Modules.Catalog.ProductImages.Commands.Delete;

/// <summary>
/// Deletes one image from the product's gallery (database row and file).
/// </summary>
public sealed class DeleteProductImageCommand : IRequest<Unit>
{
    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    public required int ProductId { get; set; }

    /// <summary>
    /// Image identifier (from the route).
    /// </summary>
    public required int ImageId { get; set; }
}
