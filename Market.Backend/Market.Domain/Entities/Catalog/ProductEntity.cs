using Market.Domain.Common;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Sales;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Represents a product in the system.
/// </summary>
public class ProductEntity : BaseEntity
{
    /// <summary>
    /// Name of the product. Unique among new products; used items can have the same name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Product description. (optional)
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Price of the product.
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Quantity of the product available in stock.
    /// </summary>
    public int StockQuantity { get; set; }

    /// <summary>
    /// Identifier of the category to which the product belongs.
    /// </summary>
    public int CategoryId { get; set; }

    /// <summary>
    /// Navigation reference to the product's category.
    /// </summary>
    public ProductCategoryEntity? Category { get; set; }

    /// <summary>
    /// IsEnabled
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Relative URL of the main product image, e.g. <c>/uploads/products/{guid}.webp</c>. (optional)
    /// Cached copy of the main image from <see cref="Images"/>; set only by the product image handlers.
    /// The client shows it as <c>apiUrl + imageUrl</c>.
    /// </summary>
    public string? ImageUrl { get; set; }

    /// <summary>
    /// Brand, e.g. "Sony", "Logitech". (optional)
    /// </summary>
    public string? Brand { get; set; }

    /// <summary>
    /// Stock keeping unit: the shop's own product code, unique among non-deleted products.
    /// </summary>
    public string Sku { get; set; } = string.Empty;

    /// <summary>
    /// New or used product.
    /// </summary>
    public ProductCondition Condition { get; set; } = ProductCondition.New;

    /// <summary>
    /// Condition grade of a used product, 1 (poor) to 5 (like new). Null for new products.
    /// </summary>
    public int? ConditionGrade { get; set; }

    /// <summary>
    /// Platform the product is made for. (optional)
    /// </summary>
    public ProductPlatform? Platform { get; set; }

    /// <summary>
    /// Warranty length in months (0 = no warranty).
    /// </summary>
    public int WarrantyMonths { get; set; }

    /// <summary>
    /// Buyback request the used item came from. (null for all other products)
    /// </summary>
    public int? SourceBuybackRequestId { get; set; }
    public BuybackRequestEntity? SourceBuybackRequest { get; set; }

    /// <summary>
    /// Image gallery of the product (one of them is the main image).
    /// </summary>
    public IReadOnlyCollection<ProductImageEntity> Images { get; private set; } = new List<ProductImageEntity>();

    /// <summary>
    /// Technical specifications of the product (name/value pairs). Read-only: rows are added through the
    /// product specification handlers, where the rules (limit, duplicate name) are checked.
    /// </summary>
    public IReadOnlyCollection<ProductSpecificationEntity> Specifications { get; private set; } = new List<ProductSpecificationEntity>();

    /// <summary>
    /// Options the customer can choose (e.g. "256 GB"). Empty when the product is sold in one version only.
    /// </summary>
    public IReadOnlyCollection<ProductVariantEntity> Variants { get; private set; } = new List<ProductVariantEntity>();

    /// <summary>
    /// Links to the product's tags. Read-only: rows are added through the product tag handlers.
    /// </summary>
    public IReadOnlyCollection<ProductTagEntity> ProductTags { get; private set; } = new List<ProductTagEntity>();

    /// <summary>
    /// Reviews of this product. The average rating is calculated from them in the queries.
    /// </summary>
    public IReadOnlyCollection<ReviewEntity> Reviews { get; private set; } = new List<ReviewEntity>();

    // Many-to-many: Users who favorited this product
    public ICollection<UserProductFavoriteEntity> FavoritedByUsers { get; private set; } = new List<UserProductFavoriteEntity>();


    ///// <summary>
    ///// Collection of order items.
    /////
    ///// **Napomena za studente:**

    ///// </summary>
    //public IReadOnlyCollection<OrderItemEntity> Items { get; set; } = new List<OrderItemEntity>();


    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NameMaxLength = 150;

        public const int DescriptionMaxLength = 1000;

        public const int ImageUrlMaxLength = 500;

        public const int BrandMaxLength = 100;

        public const int SkuMaxLength = 50;

        public const int ConditionGradeMin = 1;

        public const int ConditionGradeMax = 5;

        public const int WarrantyMonthsMax = 60;
    }
}