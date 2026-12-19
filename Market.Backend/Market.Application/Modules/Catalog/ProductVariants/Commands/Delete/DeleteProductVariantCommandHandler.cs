namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;

public sealed class DeleteProductVariantCommandHandler(IAppDbContext ctx)
    : IRequestHandler<DeleteProductVariantCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductVariantCommand request, CancellationToken ct)
    {
        // Rule 1: the option must exist and belong to the product from the route → 404.
        var variant = await ctx.ProductVariants
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.ProductId == request.ProductId, ct);

        if (variant is null)
            throw new MarketNotFoundException($"Opcija (ID={request.Id}) proizvoda (ID={request.ProductId}) nije pronađena.");

        // Rule 2: an option with stock cannot be deleted, otherwise those pieces would belong to no option → 409.
        if (variant.StockQuantity > 0)
            throw new MarketBusinessRuleException("product.variant.hasStock",
                $"Opcija \"{variant.Name}\" se ne može obrisati jer ima zalihu ({variant.StockQuantity}). " +
                "Svedite zalihu na 0 ili onemogućite opciju.");

        // Rule 3: an option that appears in orders must stay, otherwise the order would lose what the customer chose → 409.
        // Soft delete never reaches the FK (Restrict), so the database cannot protect us here.
        var isUsedInOrders = await ctx.OrderItems
            .AnyAsync(x => x.ProductVariantId == variant.Id, ct);

        if (isUsedInOrders)
            throw new MarketBusinessRuleException("product.variant.usedInOrders",
                $"Opcija \"{variant.Name}\" se ne može obrisati jer se nalazi u narudžbama. " +
                "Umjesto brisanja, onemogućite opciju.");

        // Rule 4: the same for B2B quotes → 409.
        var isUsedInB2BQuotes = await ctx.B2BQuoteItems
            .AnyAsync(x => x.ProductVariantId == variant.Id, ct);

        if (isUsedInB2BQuotes)
            throw new MarketBusinessRuleException("product.variant.usedInB2BQuotes",
                $"Opcija \"{variant.Name}\" se ne može obrisati jer se nalazi u B2B zahtjevima. " +
                "Umjesto brisanja, onemogućite opciju.");

        // Attributes belong only to this option, so they are deleted with it.
        var attributes = await ctx.ProductVariantAttributes
            .Where(x => x.ProductVariantId == variant.Id)
            .ToListAsync(ct);

        // The option also disappears from the carts of all users.
        var cartItems = await ctx.CartItems
            .Where(x => x.ProductVariantId == variant.Id)
            .ToListAsync(ct);

        // Soft delete: the unique indexes skip deleted rows, so the same name and SKU can be used again later.
        ctx.ProductVariantAttributes.RemoveRange(attributes);
        ctx.CartItems.RemoveRange(cartItems);
        ctx.ProductVariants.Remove(variant);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
