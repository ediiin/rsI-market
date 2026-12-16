using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Sales;

/// <summary>
/// One status the order got. <see cref="OrderEntity.Status"/> is the current status, these rows are the whole history.
/// </summary>
public class OrderStatusHistoryEntity : BaseEntity
{
    public int OrderId { get; set; }
    public OrderEntity Order { get; set; } = null!;

    /// <summary>
    /// Status the order got at that moment.
    /// </summary>
    public OrderStatusType Status { get; set; }

    /// <summary>
    /// When the order got this status (UTC).
    /// </summary>
    public DateTime ChangedAtUtc { get; set; }

    /// <summary>
    /// Reason or message for the customer, e.g. why the order was cancelled. (optional)
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// User who changed the status. (optional – null for rows created by the seeder)
    /// </summary>
    public int? ChangedByUserId { get; set; }
    public MarketUserEntity? ChangedByUser { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NoteMaxLength = 500;
    }
}
