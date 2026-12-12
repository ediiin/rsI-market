using Market.Domain.Common;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Join table between products and tags (many-to-many): one row means "this product has this tag".
/// </summary>
public class ProductTagEntity : BaseEntity
{
    public int ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    public int TagId { get; set; }
    public TagEntity Tag { get; set; } = null!;

    /// <summary>
    /// Single source of truth for business constraints. Used in handlers.
    /// </summary>
    public static class Constraints
    {
        public const int MaxTagsPerProduct = 10;
    }
}
