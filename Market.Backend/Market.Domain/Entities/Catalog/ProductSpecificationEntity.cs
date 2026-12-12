using Market.Domain.Common;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// One row of a product's technical specification table, e.g. "Kapacitet" = "32 GB".
/// </summary>
public class ProductSpecificationEntity : BaseEntity
{
    public int ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    /// <summary>
    /// Specification name, e.g. "Kapacitet". Unique per product (case-insensitive).
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Specification value, e.g. "32 GB (2x16 GB)".
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators, handlers and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NameMaxLength = 100;

        public const int ValueMaxLength = 200;

        public const int MaxSpecificationsPerProduct = 30;
    }
}
