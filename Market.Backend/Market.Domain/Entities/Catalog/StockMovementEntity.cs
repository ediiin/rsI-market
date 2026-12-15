using Market.Domain.Common;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// One change of a product's stock (stock ledger).
/// <see cref="ProductEntity.StockQuantity"/> is the cached current stock; every change of it gets one movement.
/// </summary>
public class StockMovementEntity : BaseEntity
{
    public int ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    /// <summary>
    /// Option whose stock changed. (optional – null for a product without options or for unassigned stock)
    /// </summary>
    public int? ProductVariantId { get; set; }
    public ProductVariantEntity? ProductVariant { get; set; }

    /// <summary>
    /// Order that took or returned the stock. (optional – only for Sale and SaleCancelled)
    /// </summary>
    public int? OrderId { get; set; }
    public OrderEntity? Order { get; set; }

    public StockMovementType Type { get; set; }

    /// <summary>
    /// Positive for goods in, negative for goods out. Never 0.
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Total product stock right after this movement (also when only one option changed).
    /// </summary>
    public int StockAfter { get; set; }

    /// <summary>
    /// Reason or reference, e.g. "Inventura 12/2026". (optional)
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// User who made the change. (optional – null for movements created by the seeder or migration)
    /// </summary>
    public int? CreatedByUserId { get; set; }
    public MarketUserEntity? CreatedByUser { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NoteMaxLength = 500;
    }
}
