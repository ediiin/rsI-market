namespace Market.Application.Modules.Catalog.Reviews.Commands.Delete;

/// <summary>
/// Deletes a review (soft delete).
/// </summary>
public sealed class DeleteReviewCommand : IRequest<Unit>
{
    public required int Id { get; set; }
}
