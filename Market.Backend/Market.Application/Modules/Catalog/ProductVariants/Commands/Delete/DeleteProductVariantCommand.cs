namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;

/// <summary>
/// Deletes one option of the product (soft delete).
/// </summary>
public sealed class DeleteProductVariantCommand : IRequest<Unit>
{
    /// <summary>
    /// Option identifier (from the route).
    /// </summary>
    public required int Id { get; set; }

    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    public required int ProductId { get; set; }
}
