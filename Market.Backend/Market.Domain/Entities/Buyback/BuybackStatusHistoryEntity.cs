using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Buyback;

/// <summary>
/// One status the request got. <see cref="BuybackRequestEntity.Status"/> is the current status, these rows are the whole history.
/// </summary>
public class BuybackStatusHistoryEntity : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequestEntity BuybackRequest { get; set; } = null!;

    /// <summary>
    /// Status the request got at that moment.
    /// </summary>
    public BuybackStatus Status { get; set; }

    /// <summary>
    /// When the request got this status (UTC).
    /// </summary>
    public DateTime ChangedAtUtc { get; set; }

    /// <summary>
    /// Reason or message, e.g. why the request was rejected. (optional)
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// User who changed the status. (optional)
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
