using Market.Domain.Common;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Says what a product option means, e.g. Name = "Boja", Value = "Crna".
/// Customers can filter products by it (a specification describes the whole product, this only one option).
/// </summary>
public class ProductVariantAttributeEntity : BaseEntity
{
    public int ProductVariantId { get; set; }

    public ProductVariantEntity ProductVariant { get; set; } = null!;

    /// <summary>
    /// Attribute name, e.g. "Memorija". Unique per option.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Attribute value, e.g. "512 GB".
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NameMaxLength = 50;

        public const int ValueMaxLength = 100;

        public const int MaxAttributesPerVariant = 10;
    }
}
