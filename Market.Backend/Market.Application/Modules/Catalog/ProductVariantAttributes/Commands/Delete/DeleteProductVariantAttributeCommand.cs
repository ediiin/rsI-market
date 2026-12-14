namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Delete;

/// <summary>
/// Deletes one attribute of a product option (soft delete).
/// </summary>
public sealed class DeleteProductVariantAttributeCommand : IRequest<Unit>
{
    /// <summary>
    /// Attribute identifier (from the route).
    /// </summary>
    public required int Id { get; set; }

    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    public required int ProductId { get; set; }

    /// <summary>
    /// Option identifier (from the route).
    /// </summary>
    public required int VariantId { get; set; }
}
