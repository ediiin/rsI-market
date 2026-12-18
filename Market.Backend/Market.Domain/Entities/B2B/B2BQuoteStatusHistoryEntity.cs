using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.B2B;

/// <summary>
/// One status the quote got. <see cref="B2BQuoteEntity.Status"/> is the current status, these rows are the whole history.
/// </summary>
public class B2BQuoteStatusHistoryEntity : BaseEntity
{
    public int B2BQuoteId { get; set; }
    public B2BQuoteEntity B2BQuote { get; set; } = null!;

    /// <summary>
    /// Status the quote got at that moment.
    /// </summary>
    public B2BQuoteStatus Status { get; set; }

    /// <summary>
    /// When the quote got this status (UTC).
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
