namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Create;

/// <summary>
/// Adds one specification (name/value pair) to a product. Returns the id of the new specification.
/// </summary>
public sealed class CreateProductSpecificationCommand : IRequest<int>
{
    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int ProductId { get; set; }

    public required string Name { get; set; }
    public required string Value { get; set; }
}
