namespace Market.Application.Modules.Catalog.ProductTags.Commands.Delete;

/// <summary>
/// Removes a tag from a product (soft delete). The tag itself stays.
/// </summary>
public sealed class DeleteProductTagCommand : IRequest<Unit>
{
    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    public required int ProductId { get; set; }

    /// <summary>
    /// Tag identifier (from the route).
    /// </summary>
    public required int TagId { get; set; }
}
