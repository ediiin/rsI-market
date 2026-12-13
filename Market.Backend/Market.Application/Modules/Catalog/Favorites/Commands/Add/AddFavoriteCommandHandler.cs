namespace Market.Application.Modules.Catalog.Favorites.Commands.Add;

public sealed class AddFavoriteCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<AddFavoriteCommand, Unit>
{
    public async Task<Unit> Handle(AddFavoriteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Rule 1: the product must be visible in the shop → 404.
        // The favorites list uses the same condition, so nobody can add a product they would not see there.
        var productExists = await ctx.Products
            .AnyAsync(x => x.Id == request.ProductId && x.IsEnabled && x.Category!.IsEnabled, ct);

        if (!productExists)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        // Rule 2: one row per user and product. A repeated click is not an error, there is just nothing to do.
        var alreadyFavorite = await ctx.UserProductFavorites
            .AnyAsync(x => x.UserId == userId && x.ProductId == request.ProductId, ct);

        if (alreadyFavorite)
            return Unit.Value;

        ctx.UserProductFavorites.Add(new UserProductFavoriteEntity
        {
            UserId = userId,
            ProductId = request.ProductId
        });

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
