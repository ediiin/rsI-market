namespace Market.Application.Modules.Catalog.Products.Commands.Delete;

public class DeleteProductCommandHandler(IAppDbContext context, IAppCurrentUser appCurrentUser)
      : IRequestHandler<DeleteProductCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        // Defense in depth: the endpoint is already protected by the "Admin" policy.
        if (!appCurrentUser.IsAdmin)
            throw new MarketForbiddenException("Samo administrator može brisati proizvode.");

        var product = await context.Products
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (product is null)
            throw new MarketNotFoundException("Proizvod nije pronađen.");

        // Soft delete never reaches the database as DELETE, so the FK (Restrict) cannot protect us here.
        // A product that appears in orders must stay, otherwise the order history would point to a deleted product.
        var isUsedInOrders = await context.OrderItems
            .AnyAsync(oi => oi.ProductId == product.Id, cancellationToken);

        if (isUsedInOrders)
            throw new MarketConflictException(
                $"Proizvod {product.Name} se ne može obrisati jer se nalazi u narudžbama. " +
                "Umjesto brisanja, onemogućite proizvod.");

        // The same for B2B quotes.
        var isUsedInB2BQuotes = await context.B2BQuoteItems
            .AnyAsync(x => x.ProductId == product.Id, cancellationToken);

        if (isUsedInB2BQuotes)
            throw new MarketConflictException(
                $"Proizvod {product.Name} se ne može obrisati jer se nalazi u B2B zahtjevima. " +
                "Umjesto brisanja, onemogućite proizvod.");

        // Discounts of this product are deleted too, otherwise they would point to a deleted product.
        var discounts = await context.Discounts
            .Where(x => x.ProductId == product.Id)
            .ToListAsync(cancellationToken);

        // The same for favorites: the product disappears from the favorites of all users.
        var favorites = await context.UserProductFavorites
            .Where(x => x.ProductId == product.Id)
            .ToListAsync(cancellationToken);

        // The same for carts of all users.
        var cartItems = await context.CartItems
            .Where(x => x.ProductId == product.Id)
            .ToListAsync(cancellationToken);

        // Options too, otherwise their SKUs would stay taken in the unique index.
        var variants = await context.ProductVariants
            .Where(x => x.ProductId == product.Id)
            .ToListAsync(cancellationToken);

        // And the attributes of those options.
        var variantAttributes = await context.ProductVariantAttributes
            .Where(x => x.ProductVariant.ProductId == product.Id)
            .ToListAsync(cancellationToken);

        context.Discounts.RemoveRange(discounts);
        context.UserProductFavorites.RemoveRange(favorites);
        context.CartItems.RemoveRange(cartItems);
        context.ProductVariantAttributes.RemoveRange(variantAttributes);
        context.ProductVariants.RemoveRange(variants);
        context.Products.Remove(product);
        await context.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
