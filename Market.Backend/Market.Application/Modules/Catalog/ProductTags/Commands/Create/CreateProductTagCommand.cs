namespace Market.Application.Modules.Catalog.ProductTags.Commands.Create;

/// <summary>
/// Adds an existing tag to a product.
/// </summary>
public sealed class CreateProductTagCommand : IRequest<Unit>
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
