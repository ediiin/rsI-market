namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Create;

/// <summary>
/// Adds an option (e.g. "256 GB") to the product.
/// </summary>
public sealed class CreateProductVariantCommand : IRequest<int>
{
    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int ProductId { get; set; }

    public required string Name { get; set; }
    public required string Sku { get; set; }

    /// <summary>
    /// Required: without a value the option would silently be free.
    /// </summary>
    public required decimal Price { get; set; }

    public bool IsEnabled { get; set; } = true;
}
