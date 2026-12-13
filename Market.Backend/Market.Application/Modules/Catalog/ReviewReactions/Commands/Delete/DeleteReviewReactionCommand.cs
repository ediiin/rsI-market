namespace Market.Application.Modules.Catalog.ReviewReactions.Commands.Delete;

/// <summary>
/// Removes the caller's reaction from a review (soft delete).
/// </summary>
public sealed class DeleteReviewReactionCommand : IRequest<Unit>
{
    public required int ReviewId { get; set; }
}
