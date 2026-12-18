namespace Market.Domain.Entities.B2B;

/// <summary>
/// Steps of a B2B quote. There is no "expired" status, see <see cref="B2BQuoteEntity.ValidUntilUtc"/>.
/// </summary>
public enum B2BQuoteStatus
{
    /// <summary>
    /// The company sent the request and waits for an offer.
    /// </summary>
    Submitted = 1,

    /// <summary>
    /// An employee made an offer; the company can accept or decline it.
    /// </summary>
    Offered = 2,

    /// <summary>
    /// An employee rejected the request. (final)
    /// </summary>
    Rejected = 3,

    /// <summary>
    /// The company accepted the offer. (final)
    /// </summary>
    Accepted = 4,

    /// <summary>
    /// The company declined the offer. (final)
    /// </summary>
    Declined = 5,

    /// <summary>
    /// The company gave up before it got an offer. (final)
    /// </summary>
    Cancelled = 6
}
