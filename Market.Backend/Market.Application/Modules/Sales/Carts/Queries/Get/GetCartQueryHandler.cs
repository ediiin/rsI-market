namespace Market.Application.Modules.Sales.Carts.Queries.Get;

public sealed class GetCartQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetCartQuery, GetCartQueryDto>
{
    public async Task<GetCartQueryDto> Handle(GetCartQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        // No paging: a cart has at most 50 items.
        var items = await ctx.CartItems
            .AsNoTracking()
            .Where(x => x.Cart.MarketUserId == userId)
            .OrderBy(x => x.Id)
            .Select(x => new GetCartQueryDtoItem
            {
                Id = x.Id,
                ProductId = x.ProductId,
                ProductName = x.Product.Name,
                ImageUrl = x.Product.ImageUrl,
                VariantId = x.ProductVariantId,
                VariantName = x.ProductVariant == null ? null : x.ProductVariant.Name,
                Quantity = x.Quantity,
                IsSavedForLater = x.IsSavedForLater,
                UnitPrice = x.ProductVariant == null ? x.Product.Price : x.ProductVariant.Price,
                // The biggest discount that applies now, the same rule as in the product list and in orders.
                DiscountPercent = ctx.Discounts
                    .Where(d => d.IsActive
                        && d.StartsAtUtc <= nowUtc
                        && (d.EndsAtUtc == null || d.EndsAtUtc > nowUtc)
                        && ((d.ProductId == null && d.CategoryId == null)
                            || d.ProductId == x.ProductId
                            || (d.CategoryId != null
                                && (d.CategoryId == x.Product.CategoryId || d.CategoryId == x.Product.Category!.ParentCategoryId))))
                    .Max(d => (int?)d.Percent) / 100m,
                AvailableStock = x.ProductVariant == null ? x.Product.StockQuantity : x.ProductVariant.StockQuantity,
                // An item without an option is not available if the product got options in the meantime.
                IsAvailable = x.Product.IsEnabled
                    && x.Product.Category!.IsEnabled
                    && (x.ProductVariant == null
                        ? !x.Product.Variants.Any() && x.Product.StockQuantity >= x.Quantity
                        : x.ProductVariant.IsEnabled && x.ProductVariant.StockQuantity >= x.Quantity)
            })
            .ToListAsync(ct);

        // Rounded the same way as in an order, so the customer sees the amount they will pay.
        foreach (var item in items)
        {
            decimal subtotal = Math.Round(item.UnitPrice * item.Quantity, 2, MidpointRounding.AwayFromZero);
            decimal discountAmount = Math.Round(subtotal * (item.DiscountPercent ?? 0m), 2, MidpointRounding.AwayFromZero);
            item.Total = subtotal - discountAmount;
        }

        return new GetCartQueryDto
        {
            Items = items.Where(x => !x.IsSavedForLater).ToList(),
            SavedItems = items.Where(x => x.IsSavedForLater).ToList(),
            TotalAmount = items.Where(x => !x.IsSavedForLater && x.IsAvailable).Sum(x => x.Total)
        };
    }
}
