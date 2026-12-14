namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Update;

/// <summary>
/// Changes the name and value of one attribute of a product option.
/// </summary>
public sealed class UpdateProductVariantAttributeCommand : IRequest<Unit>
{
    /// <summary>
    /// Attribute identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int Id { get; set; }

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
