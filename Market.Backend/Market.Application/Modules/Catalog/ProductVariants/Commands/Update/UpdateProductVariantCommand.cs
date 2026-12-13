namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Update;

/// <summary>
/// Changes one option of the product.
/// </summary>
public sealed class UpdateProductVariantCommand : IRequest<Unit>
{
    /// <summary>
    /// Option identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int ProductId { get; set; }

    public required string Name { get; set; }
    public required string Sku { get; set; }
    public required decimal Price { get; set; }

    /// <summary>
    /// Required: a default value would silently switch a disabled option on.
    /// </summary>
    public required bool IsEnabled { get; set; }
}
