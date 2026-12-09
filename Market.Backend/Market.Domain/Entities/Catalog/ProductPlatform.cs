namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Gaming platform a product is made for.
/// </summary>
public enum ProductPlatform
{
    PC = 1,
    PlayStation = 2,
    Xbox = 3,
    Nintendo = 4,

    /// <summary>
    /// Works with several platforms (e.g. a headset).
    /// </summary>
    Multi = 5
}
