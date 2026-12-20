using Market.Domain.Common;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Sales;

/// <summary>
/// Represents a customer order in the system.
/// </summary>
public class OrderEntity : BaseEntity
{
    /// <summary>
    /// Reference number (human-readable, e.g., ORD-20261019-1A2B3C4D).
    /// </summary>
    public required string ReferenceNumber { get; set; }

    /// <summary>
    /// ID of the user who placed the order.
    /// </summary>
    public required int MarketUserId { get; set; }

    /// <summary>
    /// Associated user entity. (optional)
    /// </summary>
    public MarketUserEntity? MarketUser { get; set; }

    /// <summary>
    /// Date when the order was placed (UTC).
    /// </summary>
    public required DateTime OrderedAtUtc { get; set; }

    /// <summary>
    /// Date when the order was paid (UTC). (optional)
    /// </summary>
    public DateTime? PaidAtUtc { get; set; }

    /// <summary>
    /// Current status of the order.
    /// </summary>
    public required OrderStatusType Status { get; set; }

    /// <summary>
    /// Total amount of the order in the default currency: all items + <see cref="DeliveryPrice"/>.
    /// </summary>
    public required decimal TotalAmount { get; set; }

    /// <summary>
    /// Additional notes for internal or customer use. (optional)
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// How the order is delivered. (optional – null only for orders from before the delivery was added)
    /// </summary>
    public DeliveryMethodType? DeliveryMethod { get; set; }

    /// <summary>
    /// Delivery price at the time of order, 0 for store pickup.
    /// </summary>
    public decimal DeliveryPrice { get; set; }

    // Copy of the chosen UserAddress, so a later change of that address does not change this order.
    // All are null when the order is not delivered by a courier.
    public string? DeliveryRecipientName { get; set; }
    public string? DeliveryPhone { get; set; }
    public string? DeliveryStreet { get; set; }
    public string? DeliveryCity { get; set; }
    public string? DeliveryPostalCode { get; set; }
    public string? DeliveryCountry { get; set; }

    /// <summary>
    /// B2B quote this order was made from. (null for a normal web shop order)
    /// Its items keep the agreed prices, so the order cannot be edited.
    /// </summary>
    public int? B2BQuoteId { get; set; }
    public B2BQuoteEntity? B2BQuote { get; set; }

    /// <summary>
    /// Payment of this order. Null only for orders from the time before payments.
    /// </summary>
    public PaymentEntity? Payment { get; set; }

    ///// <summary>
    ///// Collection of order items.
    /////
    ///// **Napomena za studente:**

    ///// </summary>
    public IReadOnlyCollection<OrderItemEntity> Items { get; set; } = new List<OrderItemEntity>();

    /// <summary>
    /// All statuses the order had. Empty for old orders until their next status change.
    /// </summary>
    public IReadOnlyCollection<OrderStatusHistoryEntity> StatusHistory { get; set; } = new List<OrderStatusHistoryEntity>();

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int ReferenceMaxLength = 30;

        /// <summary>
        /// Price of courier delivery in the default currency.
        /// </summary>
        public const decimal CourierPrice = 10m;
    }
}

