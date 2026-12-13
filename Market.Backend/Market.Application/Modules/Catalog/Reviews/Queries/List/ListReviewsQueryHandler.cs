namespace Market.Application.Modules.Catalog.Reviews.Queries.List;

public sealed class ListReviewsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListReviewsQuery, PageResult<ListReviewsQueryDto>>
{
    public async Task<PageResult<ListReviewsQueryDto>> Handle(ListReviewsQuery request, CancellationToken ct)
    {
        // An unknown product is 404, a product without reviews is an empty list.
        var productExists = await ctx.Products.AnyAsync(x => x.Id == request.ProductId, ct);

        if (!productExists)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        // Null for a visitor who is not logged in: then no review and no reaction is "mine".
        var userId = currentUser.UserId;

        var q = ctx.Reviews.AsNoTracking()
            .Where(x => x.ProductId == request.ProductId);

        if (request.Rating is not null)
        {
            q = q.Where(x => x.Rating == request.Rating);
        }

        // Newest first; ThenByDescending(Id) makes the order stable.
        var projectedQuery = q.OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListReviewsQueryDto
            {
                Id = x.Id,
                Rating = x.Rating,
                Comment = x.Comment,
                AuthorName = x.MarketUser.Firstname + " " + x.MarketUser.Lastname.Substring(0, 1) + ".",
                IsMine = x.MarketUserId == userId,
                LikeCount = x.Reactions.Count(r => r.IsLike),
                DislikeCount = x.Reactions.Count(r => !r.IsLike),
                // The cast to bool? gives null (not false = dislike) when the user has not reacted.
                MyReaction = x.Reactions
                    .Where(r => r.MarketUserId == userId)
                    .Select(r => (bool?)r.IsLike)
                    .FirstOrDefault(),
                CreatedAtUtc = x.CreatedAtUtc
            });

        return await PageResult<ListReviewsQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
