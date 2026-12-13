namespace Market.Application.Modules.Catalog.Favorites.Commands.Remove;

public sealed class RemoveFavoriteCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<RemoveFavoriteCommand, Unit>
{
    public async Task<Unit> Handle(RemoveFavoriteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Rule: the product must be in the caller's favorites → 404.
        // The filter by user also means that nobody can change someone else's favorites.
        var favorite = await ctx.UserProductFavorites
            .FirstOrDefaultAsync(x => x.UserId == userId && x.ProductId == request.ProductId, ct);

        if (favorite is null)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije u vašim favoritima.");

        ctx.UserProductFavorites.Remove(favorite);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
