using Market.Domain.Common;
using Market.Domain.Entities.Catalog;

namespace Market.Domain.Entities.Sales;

/// <summary>
/// One product (or one of its options) in a cart. The price is not stored here: it is always read from the catalog.
/// </summary>
public class CartItemEntity : BaseEntity
{
    public int CartId { get; set; }
    public CartEntity Cart { get; set; } = null!;

    public int ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    /// <summary>
    /// Chosen option. (null for a product without options)
    /// </summary>
    public int? ProductVariantId { get; set; }
    public ProductVariantEntity? ProductVariant { get; set; }

    public int Quantity { get; set; }

    /// <summary>
    /// A saved item waits in a separate list and is not part of the total or the order.
    /// </summary>
    public bool IsSavedForLater { get; set; }
}
