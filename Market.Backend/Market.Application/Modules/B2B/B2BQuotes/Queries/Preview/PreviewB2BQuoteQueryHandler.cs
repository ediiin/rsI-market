using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;

/// <summary>
/// The same calculation as in CreateB2BQuoteCommandHandler, but nothing is saved and the minimum is only reported.
/// </summary>
public sealed class PreviewB2BQuoteQueryHandler(IAppDbContext ctx, TimeProvider timeProvider)
    : IRequestHandler<PreviewB2BQuoteQuery, PreviewB2BQuoteQueryDto>
{
    public async Task<PreviewB2BQuoteQueryDto> Handle(PreviewB2BQuoteQuery request, CancellationToken ct)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        List<int> productIds = request.Items.Select(x => x.ProductId).ToList();

        Dictionary<int, ProductEntity> productsMap = await ctx.Products
            .Where(p => productIds.Contains(p.Id))
            .Include(p => p.Category) // the main category is needed for discounts
            .AsNoTracking()
            .ToDictionaryAsync(p => p.Id, ct);

        List<ProductVariantEntity> variants = await ctx.ProductVariants
            .Where(v => productIds.Contains(v.ProductId))
            .AsNoTracking()
            .ToListAsync(ct);

        List<DiscountEntity> activeDiscounts = await ctx.Discounts
            .Where(d => d.IsActive && d.StartsAtUtc <= nowUtc && (d.EndsAtUtc == null || d.EndsAtUtc > nowUtc))
            .AsNoTracking()
            .ToListAsync(ct);

        var items = new List<PreviewB2BQuoteQueryDtoItem>();
        decimal subtotal = 0m;

        // 1st pass: check every item, take the regular price and the catalog discount.
        foreach (var item in request.Items)
        {
            ProductEntity product = productsMap.GetValueOrDefault(item.ProductId)
                ?? throw new MarketNotFoundException($"Proizvod (ID={item.ProductId}) nije pronađen.");

            if (!product.IsEnabled || !product.Category!.IsEnabled)
                throw new MarketBusinessRuleException("b2b.product.disabled",
                    $"Proizvod {product.Name} se trenutno ne može naručiti.");

            // A used item is a single piece, so it cannot be bought in a larger quantity.
            if (product.Condition != ProductCondition.New)
                throw new MarketBusinessRuleException("b2b.product.used",
                    $"Proizvod {product.Name} je polovan i ne može se tražiti u B2B zahtjevu.");

            ProductVariantEntity? variant = null;

            if (item.VariantId is not null)
            {
                variant = variants.FirstOrDefault(v => v.Id == item.VariantId && v.ProductId == product.Id)
                    ?? throw new MarketNotFoundException($"Opcija (ID={item.VariantId}) proizvoda {product.Name} nije pronađena.");

                if (!variant.IsEnabled)
                    throw new MarketBusinessRuleException("b2b.variant.disabled",
                        $"Opcija \"{variant.Name}\" proizvoda {product.Name} je onemogućena.");
            }
            else if (variants.Any(v => v.ProductId == product.Id))
            {
                throw new MarketBusinessRuleException("b2b.variant.required",
                    $"Proizvod {product.Name} ima opcije, pa morate izabrati jednu.");
            }

            // The stock is not checked: a company may ask for more than the shop has now.
            decimal unitPrice = variant is null ? product.Price : variant.Price;

            // The biggest catalog discount, the same rule as in orders.
            int? catalogPercent = activeDiscounts
                .Where(d => (d.ProductId == null && d.CategoryId == null)
                    || d.ProductId == product.Id
                    || (d.CategoryId != null
                        && (d.CategoryId == product.CategoryId || d.CategoryId == product.Category!.ParentCategoryId)))
                .Max(d => (int?)d.Percent);

            items.Add(new PreviewB2BQuoteQueryDtoItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                VariantId = variant?.Id,
                VariantName = variant?.Name,
                Quantity = item.Quantity,
                UnitPrice = unitPrice,
                DiscountPercent = catalogPercent / 100m // 15 -> 0.15, null stays null
            });

            subtotal += RoundMoney(unitPrice * item.Quantity);
        }

        // The B2B discount depends on the total of regular prices.
        decimal? b2bPercent = subtotal >= B2BQuoteEntity.Constraints.BigDiscountFromAmount ? B2BQuoteEntity.Constraints.BigDiscountPercent
            : subtotal >= B2BQuoteEntity.Constraints.SmallDiscountFromAmount ? B2BQuoteEntity.Constraints.SmallDiscountPercent
            : null;

        decimal totalAmount = 0m;

        // 2nd pass: the bigger of the two discounts applies to each item.
        foreach (var item in items)
        {
            if (b2bPercent > (item.DiscountPercent ?? 0m))
                item.DiscountPercent = b2bPercent;

            decimal itemSubtotal = RoundMoney(item.UnitPrice * item.Quantity);
            decimal discountAmount = RoundMoney(itemSubtotal * (item.DiscountPercent ?? 0m));
            item.Total = itemSubtotal - discountAmount;
            totalAmount += item.Total;
        }

        // What the company still needs for the next step, so the page can show it.
        decimal? nextPercent = subtotal < B2BQuoteEntity.Constraints.SmallDiscountFromAmount ? B2BQuoteEntity.Constraints.SmallDiscountPercent
            : subtotal < B2BQuoteEntity.Constraints.BigDiscountFromAmount ? B2BQuoteEntity.Constraints.BigDiscountPercent
            : null;

        decimal? amountToNext = subtotal < B2BQuoteEntity.Constraints.SmallDiscountFromAmount ? B2BQuoteEntity.Constraints.SmallDiscountFromAmount - subtotal
            : subtotal < B2BQuoteEntity.Constraints.BigDiscountFromAmount ? B2BQuoteEntity.Constraints.BigDiscountFromAmount - subtotal
            : null;

        return new PreviewB2BQuoteQueryDto
        {
            Items = items,
            Subtotal = subtotal,
            B2BDiscountPercent = b2bPercent,
            TotalAmount = totalAmount,
            IsMinimumReached = subtotal >= B2BQuoteEntity.Constraints.MinimumAmount,
            NextDiscountPercent = nextPercent,
            AmountToNextDiscount = amountToNext
        };
    }

    private static decimal RoundMoney(decimal value)
    {
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
