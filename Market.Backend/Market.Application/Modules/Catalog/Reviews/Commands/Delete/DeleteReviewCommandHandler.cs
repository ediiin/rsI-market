namespace Market.Application.Modules.Catalog.Reviews.Commands.Delete;

public sealed class DeleteReviewCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<DeleteReviewCommand, Unit>
{
    public async Task<Unit> Handle(DeleteReviewCommand request, CancellationToken ct)
    {
        // Rule 1: the review must exist → 404.
        var review = await ctx.Reviews
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if (review is null)
            throw new MarketNotFoundException($"Recenzija (ID={request.Id}) nije pronađena.");

        // Rule 2: the author deletes their own review, the administrator can remove any (e.g. insults) → 403.
        if (review.MarketUserId != currentUser.UserId && !currentUser.IsAdmin)
            throw new MarketForbiddenException("Možete obrisati samo svoju recenziju.");

        // Reactions of this review are deleted too, otherwise they would point to a deleted review.
        var reactions = await ctx.ReviewReactions
            .Where(x => x.ReviewId == review.Id)
            .ToListAsync(ct);

        ctx.ReviewReactions.RemoveRange(reactions);
        ctx.Reviews.Remove(review);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
