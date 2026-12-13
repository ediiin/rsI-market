using Market.Domain.Common;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Percentage discount for one product, one category or the whole shop (when both are null).
/// </summary>
public class DiscountEntity : BaseEntity
{
    /// <summary>
    /// Name shown to the administrator, e.g. "Zimska akcija". Not unique: "Black Friday" comes every year.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Discount in whole percents, e.g. 15 = 15 %.
    /// </summary>
    public int Percent { get; set; }

    /// <summary>
    /// The only product the discount applies to. (optional)
    /// </summary>
    public int? ProductId { get; set; }
    public ProductEntity? Product { get; set; }

    /// <summary>
    /// The category the discount applies to; for a main category also its subcategories. (optional)
    /// </summary>
    public int? CategoryId { get; set; }
    public ProductCategoryEntity? Category { get; set; }

    /// <summary>
    /// The discount applies from this moment (UTC).
    /// </summary>
    public DateTime StartsAtUtc { get; set; }

    /// <summary>
    /// The discount applies until this moment (UTC). Null means "no end". (optional)
    /// </summary>
    public DateTime? EndsAtUtc { get; set; }

    /// <summary>
    /// The administrator can switch a discount off before it ends.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NameMaxLength = 100;

        public const int PercentMin = 1;

        public const int PercentMax = 90;
    }
}
