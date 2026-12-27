using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Sales;
using System.Globalization;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;

public sealed class AcceptB2BQuoteCommandHandler(
    IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider, ICurrencyConverter currencyConverter)
    : IRequestHandler<AcceptB2BQuoteCommand, int>
{
    public async Task<int> Handle(AcceptB2BQuoteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer accepts their own offer; for everybody else (also the staff) it does not exist here.
        var quote = await ctx.B2BQuotes
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"B2B zahtjev (ID={request.Id}) nije pronađen.");

        if (quote.Status != B2BQuoteStatus.Offered)
            throw new MarketBusinessRuleException("b2b.quote.accept.notAllowed",
                $"Zahtjev {quote.ReferenceNumber} nema ponudu koja čeka vaš odgovor.");

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        // Rule: there is no "expired" status, the date decides.
        if (quote.ValidUntilUtc < nowUtc)
            throw new MarketBusinessRuleException("b2b.quote.expired",
                $"Ponuda {quote.ReferenceNumber} je istekla {quote.ValidUntilUtc:dd.MM.yyyy.} Pošaljite novi zahtjev.");

        var order = new OrderEntity
        {
            ReferenceNumber = GenerateReferenceNumber(nowUtc),
            MarketUserId = userId,
            OrderedAtUtc = nowUtc,
            Status = OrderStatusType.Draft, // an employee confirms it like every order, then the stock is taken
            TotalAmount = 0m,
            Note = request.Note.TrimToNull(),
            DeliveryMethod = request.DeliveryMethod,
            B2BQuoteId = quote.Id
        };
        ctx.Orders.Add(order);

        ctx.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            Order = order,
            Status = OrderStatusType.Draft,
            ChangedAtUtc = nowUtc,
            ChangedByUserId = userId
        });

        if (request.DeliveryMethod == DeliveryMethodType.Courier)
        {
            // MarketUserId in the filter: nobody can order to an address of another customer.
            var address = await ctx.UserAddresses
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == request.AddressId && x.MarketUserId == userId, ct)
                ?? throw new MarketNotFoundException($"Adresa (ID={request.AddressId}) nije pronađena.");

            // The address is copied, so a later change or delete does not change this order.
            order.DeliveryRecipientName = address.RecipientName;
            order.DeliveryPhone = address.Phone;
            order.DeliveryStreet = address.Street;
            order.DeliveryCity = address.City;
            order.DeliveryPostalCode = address.PostalCode;
            order.DeliveryCountry = address.Country;
        }

        // Rule: delivery is free for B2B orders, so DeliveryPrice stays 0 also for a courier.

        // Only the items the shop offered.
        var offeredItems = quote.Items.Where(x => x.OfferedQuantity > 0).ToList();

        // Current stock of those products and options, one query each.
        List<int> productIds = offeredItems.Select(x => x.ProductId).ToList();

        var products = await ctx.Products
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.StockQuantity })
            .ToDictionaryAsync(p => p.Id, ct);

        var variants = await ctx.ProductVariants
            .Where(v => productIds.Contains(v.ProductId))
            .Select(v => new { v.Id, v.Name, v.StockQuantity })
            .ToDictionaryAsync(v => v.Id, ct);

        foreach (var item in offeredItems)
        {
            var product = products[item.ProductId];
            int quantity = item.OfferedQuantity!.Value;

            // Stock is only checked here, the same as for a normal order. It is taken when the order is confirmed.
            var variant = item.ProductVariantId is null ? null : variants[item.ProductVariantId.Value];
            int availableStock = variant is null ? product.StockQuantity : variant.StockQuantity;
            if (quantity > availableStock)
            {
                string productName = variant is null ? product.Name : $"{product.Name} ({variant.Name})";
                throw new MarketBusinessRuleException("b2b.accept.insufficientStock",
                    $"Nema dovoljno zaliha za proizvod {productName} (dostupno: {availableStock}, ponuđeno: {quantity}).");
            }

            // The agreed price and discount from the offer; the catalog is not read again.
            decimal subtotal = RoundMoney(item.UnitPrice * quantity);
            decimal? discountAmount = item.DiscountPercent is null ? null : RoundMoney(subtotal * item.DiscountPercent.Value);
            decimal total = subtotal - (discountAmount ?? 0m);

            ctx.OrderItems.Add(new OrderItemEntity
            {
                Order = order,
                ProductId = item.ProductId,
                ProductVariantId = item.ProductVariantId,
                Quantity = quantity,
                UnitPrice = item.UnitPrice,
                Subtotal = subtotal,
                DiscountPercent = item.DiscountPercent,
                DiscountAmount = discountAmount,
                Total = total
            });

            // Same rounding as in the offer, so the order total equals the quote total.
            order.TotalAmount += total;
        }

        // Prices and orders stay in KM, only the payment is converted. The applied rate is saved with it.
        var conversion = await currencyConverter.ConvertAsync(
            order.TotalAmount, PaymentEntity.Constraints.BaseCurrencyCode, request.CurrencyCode!, nowUtc, ct);

        int currencyId = await ctx.Currencies
            .Where(x => x.Code == conversion.To)
            .Select(x => x.Id)
            .FirstAsync(ct);

        ctx.Payments.Add(new PaymentEntity
        {
            Order = order,
            Method = request.PaymentMethod!.Value,
            Status = PaymentStatusType.Pending,
            CurrencyId = currencyId,
            Amount = conversion.ConvertedAmount,
            ExchangeRate = conversion.ToRateToBase
        });

        quote.Status = B2BQuoteStatus.Accepted;

        ctx.B2BQuoteStatusHistories.Add(new B2BQuoteStatusHistoryEntity
        {
            B2BQuoteId = quote.Id,
            Status = B2BQuoteStatus.Accepted,
            ChangedAtUtc = nowUtc,
            ChangedByUserId = userId
        });

        // One save for the quote and the order. Status is a concurrency token: a second accept at the same time fails (409).
        await ctx.SaveChangesAsync(ct);

        return order.Id;
    }

    /// <summary>
    /// Human-readable reference number, e.g. <c>ORD-20261019-1A2B3C4D</c>, the same as for a normal order.
    /// </summary>
    private static string GenerateReferenceNumber(DateTime nowUtc)
    {
        var random = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return string.Create(CultureInfo.InvariantCulture, $"ORD-{nowUtc:yyyyMMdd}-{random}");
    }

    private static decimal RoundMoney(decimal value)
    {
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
