namespace Market.Application.Modules.Catalog.Reviews.Commands.Update;

public sealed class UpdateReviewCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<UpdateReviewCommand, Unit>
{
    public async Task<Unit> Handle(UpdateReviewCommand request, CancellationToken ct)
    {
        // Rule 1: the review must exist → 404.
        var review = await ctx.Reviews
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if (review is null)
            throw new MarketNotFoundException($"Recenzija (ID={request.Id}) nije pronađena.");

        // Rule 2: only the author can change it, not even the administrator → 403.
        if (review.MarketUserId != currentUser.UserId)
            throw new MarketForbiddenException("Možete mijenjati samo svoju recenziju.");

        review.Rating = request.Rating;
        review.Comment = request.Comment.TrimToNull();

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
