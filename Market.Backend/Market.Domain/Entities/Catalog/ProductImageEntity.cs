using Market.Domain.Common;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// One image in a product's gallery.
/// Every product with images has exactly one main image; <see cref="ProductEntity.ImageUrl"/> is its cached copy,
/// so product lists, the catalog and the cart can show the main image without reading this table.
/// </summary>
public class ProductImageEntity : BaseEntity
{
    public int ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    /// <summary>
    /// Relative URL of the stored file, e.g. <c>/uploads/products/{guid}.webp</c>.
    /// </summary>
    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>
    /// Main image of the product: shown first and copied to <see cref="ProductEntity.ImageUrl"/>.
    /// </summary>
    public bool IsMain { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators, handlers and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int ImageUrlMaxLength = 500;

        public const int MaxImagesPerProduct = 8;
    }
}
