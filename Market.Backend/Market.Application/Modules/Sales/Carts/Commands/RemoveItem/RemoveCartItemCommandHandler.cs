namespace Market.Application.Modules.Sales.Carts.Commands.RemoveItem;

public sealed class RemoveCartItemCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<RemoveCartItemCommand, Unit>
{
    public async Task<Unit> Handle(RemoveCartItemCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // The filter by user means that nobody can remove an item from someone else's cart.
        var item = await ctx.CartItems
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.Cart.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"Stavka korpe (ID={request.Id}) nije pronađena.");

        ctx.CartItems.Remove(item);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
