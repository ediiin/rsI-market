namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Update;

/// <summary>
/// Changes the name and value of one product specification.
/// </summary>
public sealed class UpdateProductSpecificationCommand : IRequest<Unit>
{
    /// <summary>
    /// Specification identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    [JsonIgnore]
    public int ProductId { get; set; }

    public required string Name { get; set; }
    public required string Value { get; set; }
}
