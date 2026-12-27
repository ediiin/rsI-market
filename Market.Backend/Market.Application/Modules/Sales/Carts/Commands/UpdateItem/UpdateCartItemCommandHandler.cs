namespace Market.Application.Modules.Sales.Carts.Commands.UpdateItem;

public sealed class UpdateCartItemCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<UpdateCartItemCommand, Unit>
{
    public async Task<Unit> Handle(UpdateCartItemCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // The filter by user means that nobody can change an item in someone else's cart.
        var item = await ctx.CartItems
            .Include(x => x.Product).ThenInclude(x => x.Category)
            .Include(x => x.ProductVariant)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.Cart.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"Stavka korpe (ID={request.Id}) nije pronađena.");

        // Only an item in the cart must be available; anything can be saved for later.
        if (request.IsSavedForLater == false)
        {
            if (!item.Product.IsEnabled || !item.Product.Category!.IsEnabled || item.ProductVariant is { IsEnabled: false })
                throw new MarketBusinessRuleException("cart.product.disabled",
                    $"Proizvod {item.Product.Name} se trenutno ne može naručiti.");

            int availableStock = item.ProductVariant is null ? item.Product.StockQuantity : item.ProductVariant.StockQuantity;
            if (request.Quantity > availableStock)
            {
                string productName = item.ProductVariant is null ? item.Product.Name : $"{item.Product.Name} ({item.ProductVariant.Name})";
                throw new MarketBusinessRuleException("cart.product.insufficientStock",
                    $"Nema dovoljno zaliha za proizvod {productName} (dostupno: {availableStock}, traženo: {request.Quantity}).");
            }
        }

        item.Quantity = request.Quantity;
        item.IsSavedForLater = request.IsSavedForLater!.Value;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
