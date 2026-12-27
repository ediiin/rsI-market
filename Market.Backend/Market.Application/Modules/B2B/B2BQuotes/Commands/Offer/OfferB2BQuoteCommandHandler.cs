using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Offer;

public sealed class OfferB2BQuoteCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<OfferB2BQuoteCommand, Unit>
{
    public async Task<Unit> Handle(OfferB2BQuoteCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može napraviti ponudu.");

        var quote = await ctx.B2BQuotes
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"B2B zahtjev (ID={request.Id}) nije pronađen.");

        // Rule: the staff can also send a request, but somebody else has to review it.
        if (quote.MarketUserId == currentUser.UserId)
            throw new MarketBusinessRuleException("b2b.review.ownRequest",
                "Ne možete pregledati svoj B2B zahtjev.");

        // Rule: only a request that waits for a review; an offer is made once.
        if (quote.Status != B2BQuoteStatus.Submitted)
            throw new MarketBusinessRuleException("b2b.review.notSubmitted",
                $"Zahtjev {quote.ReferenceNumber} je već pregledan ili otkazan.");

        // Rule: every item of this request, exactly once (the validator already rejects the same item twice).
        if (request.Items.Count != quote.Items.Count
            || request.Items.Any(i => !quote.Items.Any(x => x.Id == i.ItemId)))
            throw new MarketBusinessRuleException("b2b.offer.itemsMismatch",
                "Ponuda mora sadržavati sve stavke zahtjeva, svaku tačno jednom.");

        // Current stock of the products and options in this request, one query each.
        List<int> productIds = quote.Items.Select(x => x.ProductId).ToList();

        var products = await ctx.Products
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.StockQuantity })
            .ToDictionaryAsync(p => p.Id, ct);

        var variants = await ctx.ProductVariants
            .Where(v => productIds.Contains(v.ProductId))
            .Select(v => new { v.Id, v.Name, v.StockQuantity })
            .ToDictionaryAsync(v => v.Id, ct);

        decimal totalAmount = 0m;

        foreach (var offered in request.Items)
        {
            var item = quote.Items.First(x => x.Id == offered.ItemId);
            var product = products[item.ProductId];

            if (offered.OfferedQuantity > item.RequestedQuantity)
                throw new MarketBusinessRuleException("b2b.offer.moreThanRequested",
                    $"Za proizvod {product.Name} je traženo {item.RequestedQuantity} komada, ne možete ponuditi više.");

            // Rule: we offer only what we have; the stock is taken later, when the order is confirmed.
            var variant = item.ProductVariantId is null ? null : variants[item.ProductVariantId.Value];
            int stock = variant is null ? product.StockQuantity : variant.StockQuantity;
            if (offered.OfferedQuantity > stock)
            {
                string productName = variant is null ? product.Name : $"{product.Name} ({variant.Name})";
                throw new MarketBusinessRuleException("b2b.offer.notEnoughStock",
                    $"Za proizvod {productName} možete ponuditi najviše {stock} komada (stanje na zalihi).");
            }

            // Rule: the company already saw this discount when it sent the request, so it can only go up.
            decimal currentPercent = item.DiscountPercent ?? 0m;
            if (offered.DiscountPercent < currentPercent)
                throw new MarketBusinessRuleException("b2b.offer.discountLowered",
                    $"Popust za proizvod {product.Name} ne može biti manji od {currentPercent * 100:0.##} %.");

            // The unit price stays the one from the request.
            item.OfferedQuantity = offered.OfferedQuantity;
            item.DiscountPercent = offered.DiscountPercent;

            // The same calculation as in the request, but on the offered quantity.
            decimal itemSubtotal = RoundMoney(item.UnitPrice * offered.OfferedQuantity);
            decimal discountAmount = RoundMoney(itemSubtotal * offered.DiscountPercent);
            totalAmount += itemSubtotal - discountAmount;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        // No minimum here: 500 KM is a rule for the company, the employee decides what the shop can give.
        quote.TotalAmount = totalAmount;
        quote.ValidUntilUtc = nowUtc.AddDays(request.ValidDays);
        quote.Status = B2BQuoteStatus.Offered;

        ctx.B2BQuoteStatusHistories.Add(new B2BQuoteStatusHistoryEntity
        {
            B2BQuoteId = quote.Id,
            Status = B2BQuoteStatus.Offered,
            ChangedAtUtc = nowUtc,
            Note = request.Note.TrimToNull(),
            ChangedByUserId = currentUser.UserId
        });

        // Status is a concurrency token: if another employee or the company was faster, this save fails (409).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }

    private static decimal RoundMoney(decimal value)
    {
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
