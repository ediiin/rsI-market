using Market.Domain.Common;
using Market.Domain.Entities.Catalog;

namespace Market.Domain.Entities.B2B;

/// <summary>
/// One product of a B2B quote.
/// </summary>
public class B2BQuoteItemEntity : BaseEntity
{
    public int B2BQuoteId { get; set; }
    public B2BQuoteEntity B2BQuote { get; set; } = null!;

    public int ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    /// <summary>
    /// Chosen option. (null for a product without options)
    /// </summary>
    public int? ProductVariantId { get; set; }
    public ProductVariantEntity? ProductVariant { get; set; }

    /// <summary>
    /// How many pieces the company wants. It can be more than the current stock.
    /// </summary>
    public int RequestedQuantity { get; set; }

    /// <summary>
    /// How many pieces the shop offers. (null until an offer is made)
    /// </summary>
    public int? OfferedQuantity { get; set; }

    /// <summary>
    /// Regular price of one piece (product or option) when the request was sent.
    /// A later change in the catalog does not change the quote.
    /// </summary>
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Discount as a fraction, the same as on order items: 0.10 = 10 %. (null = no discount)
    /// </summary>
    public decimal? DiscountPercent { get; set; }
}
