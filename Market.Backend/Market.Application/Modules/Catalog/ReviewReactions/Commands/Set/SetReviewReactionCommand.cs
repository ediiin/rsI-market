namespace Market.Application.Modules.Catalog.ReviewReactions.Commands.Set;

/// <summary>
/// Sets the caller's reaction to a review: creates it, or changes a like to a dislike and back.
/// </summary>
public sealed class SetReviewReactionCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int ReviewId { get; set; }

    /// <summary>
    /// True = like, false = dislike. Required: without a value it would silently become a dislike.
    /// </summary>
    public required bool IsLike { get; set; }
}
