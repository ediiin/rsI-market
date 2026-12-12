using Market.Domain.Common;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Short label shared by many products, e.g. "RGB" or "Wireless". Used to filter products across categories.
/// </summary>
public class TagEntity : BaseEntity
{
    /// <summary>
    /// Tag name, e.g. "RGB". Unique among non-deleted tags (case-insensitive).
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Links to the products that have this tag.
    /// </summary>
    public IReadOnlyCollection<ProductTagEntity> ProductTags { get; private set; } = new List<ProductTagEntity>();

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NameMaxLength = 50;
    }
}

