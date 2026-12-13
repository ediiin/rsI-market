namespace Market.Application.Modules.Catalog.ReviewReactions.Commands.Set;

public sealed class SetReviewReactionCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<SetReviewReactionCommand, Unit>
{
    public async Task<Unit> Handle(SetReviewReactionCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Rule 1: the review must exist → 404.
        var review = await ctx.Reviews.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ReviewId, ct);

        if (review is null)
            throw new MarketNotFoundException($"Recenzija (ID={request.ReviewId}) nije pronađena.");

        // Rule 2: the author cannot like their own review → 409.
        if (review.MarketUserId == userId)
            throw new MarketBusinessRuleException("review.reaction.ownReview",
                "Ne možete reagovati na svoju recenziju.");

        // One row per user and review: the first click creates it, the next ones only change it.
        var reaction = await ctx.ReviewReactions
            .FirstOrDefaultAsync(x => x.ReviewId == request.ReviewId && x.MarketUserId == userId, ct);

        if (reaction is null)
        {
            reaction = new ReviewReactionEntity
            {
                ReviewId = request.ReviewId,
                MarketUserId = userId
            };

            ctx.ReviewReactions.Add(reaction);
        }

        reaction.IsLike = request.IsLike;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
