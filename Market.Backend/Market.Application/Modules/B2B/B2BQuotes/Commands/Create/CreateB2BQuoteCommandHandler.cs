using Market.Domain.Entities.B2B;
using System.Globalization;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Create;

public sealed class CreateB2BQuoteCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CreateB2BQuoteCommand, int>
{
    public async Task<int> Handle(CreateB2BQuoteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var quote = new B2BQuoteEntity
        {
            ReferenceNumber = GenerateReferenceNumber(nowUtc),
            MarketUserId = userId,
            CompanyName = request.CompanyName.Trim(),
            CompanyIdNumber = request.CompanyIdNumber,
            ContactName = request.ContactName.Trim(),
            ContactPhone = request.ContactPhone.Trim(),
            Note = request.Note.TrimToNull(),
            Status = B2BQuoteStatus.Submitted
        };
        ctx.B2BQuotes.Add(quote);

        // The first row of the status history.
        ctx.B2BQuoteStatusHistories.Add(new B2BQuoteStatusHistoryEntity
        {
            B2BQuote = quote,
            Status = B2BQuoteStatus.Submitted,
            ChangedAtUtc = nowUtc,
            ChangedByUserId = userId
        });

        // Products and options of all items with one query each.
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

        var items = new List<B2BQuoteItemEntity>();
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

            // The price is copied, so a later change in the catalog does not change this quote.
            items.Add(new B2BQuoteItemEntity
            {
                B2BQuote = quote,
                ProductId = product.Id,
                ProductVariantId = variant?.Id,
                RequestedQuantity = item.Quantity,
                UnitPrice = unitPrice,
                DiscountPercent = catalogPercent / 100m // 15 -> 0.15, null stays null
            });

            subtotal += RoundMoney(unitPrice * item.Quantity);
        }

        // Rule: B2B is for larger amounts; this depends on the prices in the database, so it is checked here.
        if (subtotal < B2BQuoteEntity.Constraints.MinimumAmount)
            throw new MarketBusinessRuleException("b2b.quote.minimumAmount",
                $"Najmanji iznos B2B zahtjeva je {B2BQuoteEntity.Constraints.MinimumAmount:0} KM, a vaš je {subtotal:0.00} KM.");

        // The B2B discount depends on the total of regular prices.
        decimal b2bPercent = subtotal >= B2BQuoteEntity.Constraints.BigDiscountFromAmount
            ? B2BQuoteEntity.Constraints.BigDiscountPercent
            : B2BQuoteEntity.Constraints.SmallDiscountPercent;

        // 2nd pass: the bigger of the two discounts applies to each item.
        foreach (var item in items)
        {
            if (b2bPercent > (item.DiscountPercent ?? 0m))
                item.DiscountPercent = b2bPercent;

            decimal itemSubtotal = RoundMoney(item.UnitPrice * item.RequestedQuantity);
            decimal discountAmount = RoundMoney(itemSubtotal * item.DiscountPercent!.Value);
            quote.TotalAmount += itemSubtotal - discountAmount;
        }

        ctx.B2BQuoteItems.AddRange(items);
        await ctx.SaveChangesAsync(ct);

        return quote.Id;
    }

    /// <summary>
    /// Human-readable reference number, e.g. <c>B2B-20261218-1A2B3C4D</c> (date + 8 random hex characters).
    /// </summary>
    private static string GenerateReferenceNumber(DateTime nowUtc)
    {
        var random = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return string.Create(CultureInfo.InvariantCulture, $"B2B-{nowUtc:yyyyMMdd}-{random}");
    }

    private static decimal RoundMoney(decimal value)
    {
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
