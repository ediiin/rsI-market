namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Create;

/// <summary>
/// Adds an attribute (e.g. Boja = Crna) to one option of the product.
/// </summary>
public sealed class CreateProductVariantAttributeCommand : IRequest<int>
{
    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int ProductId { get; set; }

    /// <summary>
    /// Option identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int VariantId { get; set; }

    public required string Name { get; set; }
    public required string Value { get; set; }
}
