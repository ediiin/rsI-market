using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Like or dislike that a user leaves on someone else's review.
/// </summary>
public class ReviewReactionEntity : BaseEntity
{
    public int ReviewId { get; set; }
    public ReviewEntity Review { get; set; } = null!;

    /// <summary>
    /// The user who reacted.
    /// </summary>
    public int MarketUserId { get; set; }
    public MarketUserEntity MarketUser { get; set; } = null!;

    /// <summary>
    /// True = like, false = dislike. "No reaction" means that there is no row.
    /// </summary>
    public bool IsLike { get; set; }
}
