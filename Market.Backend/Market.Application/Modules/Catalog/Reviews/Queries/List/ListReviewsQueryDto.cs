namespace Market.Application.Modules.Catalog.Reviews.Queries.List;

public sealed class ListReviewsQueryDto
{
    public required int Id { get; init; }
    public required int Rating { get; init; }
    public required string? Comment { get; init; }

    /// <summary>First name and the initial of the last name, e.g. "Nina B.": the list is public.</summary>
    public required string AuthorName { get; init; }

    /// <summary>True when the logged-in user wrote this review, so the client can offer edit and delete.</summary>
    public required bool IsMine { get; init; }

    public required int LikeCount { get; init; }
    public required int DislikeCount { get; init; }

    /// <summary>Reaction of the logged-in user: true = like, false = dislike, null = none.</summary>
    public required bool? MyReaction { get; init; }

    public required DateTime CreatedAtUtc { get; init; }
}
