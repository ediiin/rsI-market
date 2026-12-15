using Market.Domain.Common;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// One option of a product that the customer can choose, e.g. "256 GB" or "Crna".
/// The description, images and reviews belong to the product; the option has its own SKU and price.
/// </summary>
public class ProductVariantEntity : BaseEntity
{
    public int ProductId { get; set; }

    public ProductEntity Product { get; set; } = null!;

    /// <summary>
    /// Name shown to the customer. Unique per product.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Stock keeping unit of this option. Unique among all options.
    /// </summary>
    public string Sku { get; set; } = string.Empty;

    /// <summary>
    /// Full price of this option (not a difference to the product price).
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Current stock of this option. It is included in the total stock of the product
    /// and changes only together with a stock movement.
    /// </summary>
    public int StockQuantity { get; set; }

    /// <summary>
    /// Only enabled options are visible to customers.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// What this option means, e.g. Boja = Crna. Used to filter products.
    /// </summary>
    public IReadOnlyCollection<ProductVariantAttributeEntity> Attributes { get; private set; } = new List<ProductVariantAttributeEntity>();

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NameMaxLength = 100;

        public const int SkuMaxLength = 50;

        public const int MaxVariantsPerProduct = 20;
    }
}
