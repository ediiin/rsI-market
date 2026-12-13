namespace Market.Application.Modules.Catalog.ReviewReactions.Commands.Delete;

public sealed class DeleteReviewReactionCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<DeleteReviewReactionCommand, Unit>
{
    public async Task<Unit> Handle(DeleteReviewReactionCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Rule: the caller must have a reaction on this review → 404.
        // The filter by user also means that nobody can remove someone else's reaction.
        var reaction = await ctx.ReviewReactions
            .FirstOrDefaultAsync(x => x.ReviewId == request.ReviewId && x.MarketUserId == userId, ct);

        if (reaction is null)
            throw new MarketNotFoundException($"Niste reagovali na recenziju (ID={request.ReviewId}).");

        ctx.ReviewReactions.Remove(reaction);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
