namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Reason for a change of a product's stock.
/// </summary>
public enum StockMovementType
{
    /// <summary>
    /// Starting stock when the product is created.
    /// </summary>
    Initial = 1,

    /// <summary>
    /// New goods arrived (always positive).
    /// </summary>
    Restock = 2,

    /// <summary>
    /// Sold through an order (always negative).
    /// </summary>
    Sale = 3,

    /// <summary>
    /// Used item bought back from a customer (always positive).
    /// </summary>
    Buyback = 4,

    /// <summary>
    /// Manual fix after a stock count, damage or loss (positive or negative).
    /// </summary>
    Correction = 5,

    /// <summary>
    /// Returned to stock because a confirmed or paid order was cancelled (always positive).
    /// </summary>
    SaleCancelled = 6
}
