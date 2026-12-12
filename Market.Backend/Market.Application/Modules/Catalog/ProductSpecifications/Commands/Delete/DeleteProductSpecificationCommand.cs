namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Delete;

/// <summary>
/// Deletes one specification of the product (soft delete).
/// </summary>
public sealed class DeleteProductSpecificationCommand : IRequest<Unit>
{
    /// <summary>
    /// Specification identifier (from the route).
    /// </summary>
    public required int Id { get; set; }

    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    public required int ProductId { get; set; }
}
