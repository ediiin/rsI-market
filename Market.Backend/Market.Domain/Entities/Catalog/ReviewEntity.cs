using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Catalog;

/// <summary>
/// Rating and optional comment that a customer leaves for a product they have bought.
/// </summary>
public class ReviewEntity : BaseEntity
{
    public int ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    /// <summary>
    /// Author of the review.
    /// </summary>
    public int MarketUserId { get; set; }
    public MarketUserEntity MarketUser { get; set; } = null!;

    /// <summary>
    /// Rating in stars, from 1 (worst) to 5 (best).
    /// </summary>
    public int Rating { get; set; }

    /// <summary>
    /// Text of the review. (optional)
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Likes and dislikes of this review. They are counted in the queries.
    /// </summary>
    public IReadOnlyCollection<ReviewReactionEntity> Reactions { get; private set; } = new List<ReviewReactionEntity>();

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int RatingMin = 1;

        public const int RatingMax = 5;

        public const int CommentMaxLength = 1000;
    }
}
