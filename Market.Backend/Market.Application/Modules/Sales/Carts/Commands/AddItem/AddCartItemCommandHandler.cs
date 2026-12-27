using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Carts.Commands.AddItem;

public sealed class AddCartItemCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<AddCartItemCommand, int>
{
    public async Task<int> Handle(AddCartItemCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // The same rules for the product and the option as in an order.
        var product = await ctx.Products
            .Include(x => x.Category)
            .Include(x => x.Variants)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ProductId, ct)
            ?? throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        if (!product.IsEnabled || !product.Category!.IsEnabled)
            throw new MarketBusinessRuleException("cart.product.disabled",
                $"Proizvod {product.Name} se trenutno ne može naručiti.");

        ProductVariantEntity? variant = null;

        if (request.VariantId is not null)
        {
            variant = product.Variants.FirstOrDefault(v => v.Id == request.VariantId)
                ?? throw new MarketNotFoundException($"Opcija (ID={request.VariantId}) proizvoda {product.Name} nije pronađena.");

            if (!variant.IsEnabled)
                throw new MarketBusinessRuleException("cart.variant.disabled",
                    $"Opcija \"{variant.Name}\" proizvoda {product.Name} se trenutno ne može naručiti.");
        }
        else if (product.Variants.Count > 0)
        {
            throw new MarketBusinessRuleException("cart.variant.required",
                $"Proizvod {product.Name} ima opcije, pa morate izabrati jednu.");
        }

        var cart = await ctx.Carts
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.MarketUserId == userId, ct);

        // The cart is created with the first product.
        if (cart is null)
        {
            cart = new CartEntity { MarketUserId = userId };
            ctx.Carts.Add(cart);
        }

        var item = cart.Items.FirstOrDefault(x => x.ProductId == product.Id && x.ProductVariantId == request.VariantId);

        // Already in the cart: the quantity is added. Saved for later: it comes back with the new quantity.
        int newQuantity = item is null || item.IsSavedForLater ? request.Quantity : item.Quantity + request.Quantity;

        if (newQuantity > CartEntity.Constraints.MaxQuantityPerItem)
            throw new MarketBusinessRuleException("cart.item.maxQuantity",
                $"U korpi može biti najviše {CartEntity.Constraints.MaxQuantityPerItem} komada istog proizvoda.");

        // The cart does not reserve stock; the order checks it again.
        int availableStock = variant is null ? product.StockQuantity : variant.StockQuantity;
        if (newQuantity > availableStock)
        {
            string productName = variant is null ? product.Name : $"{product.Name} ({variant.Name})";
            throw new MarketBusinessRuleException("cart.product.insufficientStock",
                $"Nema dovoljno zaliha za proizvod {productName} (dostupno: {availableStock}, traženo ukupno: {newQuantity}).");
        }

        if (item is null)
        {
            if (cart.Items.Count >= CartEntity.Constraints.MaxItems)
                throw new MarketBusinessRuleException("cart.maxItems",
                    $"Korpa može imati najviše {CartEntity.Constraints.MaxItems} različitih proizvoda.");

            item = new CartItemEntity
            {
                Cart = cart,
                ProductId = product.Id,
                ProductVariantId = request.VariantId
            };
            ctx.CartItems.Add(item);
        }

        item.Quantity = newQuantity;
        item.IsSavedForLater = false;

        // Two requests at the same time: the unique indexes and the concurrency token on Quantity give 409 to the slower one.
        await ctx.SaveChangesAsync(ct);

        return item.Id;
    }
}
