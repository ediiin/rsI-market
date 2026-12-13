namespace Market.Application.Modules.Catalog.Reviews.Queries.List;

public sealed class ListReviewsQuery : BasePagedQuery<ListReviewsQueryDto>
{
    /// <summary>Reviews of this product.</summary>
    public int ProductId { get; init; }

    /// <summary>Only reviews with this rating (1-5). (optional)</summary>
    public int? Rating { get; init; }
}
