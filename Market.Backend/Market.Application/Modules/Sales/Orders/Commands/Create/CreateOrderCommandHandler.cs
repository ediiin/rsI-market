using Market.Domain.Entities.Sales;
using System.Globalization;

namespace Market.Application.Modules.Sales.Orders.Commands.Create;

public class CreateOrderCommandHandler(
    IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider, ICurrencyConverter currencyConverter)
    : IRequestHandler<CreateOrderCommand, int>
{
    public async Task<int> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        // Input format (items not empty, quantities, duplicates) is checked by CreateOrderCommandValidator.
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        #region Create order and set basic properties
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var order = new OrderEntity
        {
            ReferenceNumber = GenerateReferenceNumber(nowUtc),
            MarketUserId = userId,
            OrderedAtUtc = nowUtc,
            Status = OrderStatusType.Draft,
            TotalAmount = 0m, //
            Note = request.Note,
            DeliveryMethod = request.DeliveryMethod
        };
        ctx.Orders.Add(order);

        // The first row of the status history.
        ctx.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            Order = order,
            Status = order.Status,
            ChangedAtUtc = nowUtc,
            ChangedByUserId = userId
        });
        #endregion

        #region Set the delivery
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

            // The price valid now is copied too: a later change in the settings does not change this order.
            order.DeliveryPrice = await ctx.ShopSettings.Select(x => x.CourierPrice).SingleAsync(ct);
        }

        // The total starts with the delivery price, the items are added below.
        order.TotalAmount = order.DeliveryPrice;
        #endregion

        #region Load products from database and prepare a map

        // pokupiti sve id-ove proizvoda koji se naručuju
        List<int> productIds = request.Items.Select(ri => ri.ProductId).ToList(); // ne treba hashset jer filter se radi u bazi

        List<ProductEntity> products = await ctx.Products
            .Where(p => productIds.Contains(p.Id)) //<-- dorada nakon nastave za poboljsanje performansi: filtrirati samo proizvode koji su u request.Items
            .Include(p => p.Category) // the main category is needed for discounts
            .AsNoTracking()
            .ToListAsync(ct);

        Dictionary<int, ProductEntity> productsMap = products.ToDictionary(x => x.Id);

        // All options of those products, also the disabled ones. One query for all items.
        List<ProductVariantEntity> variants = await ctx.ProductVariants
            .Where(v => productIds.Contains(v.ProductId))
            .AsNoTracking()
            .ToListAsync(ct);
        #endregion

        #region Create order items and calculate totals

        // Discounts that apply at this moment. One query for all items.
        List<DiscountEntity> activeDiscounts = await ctx.Discounts
            .Where(d => d.IsActive && d.StartsAtUtc <= nowUtc && (d.EndsAtUtc == null || d.EndsAtUtc > nowUtc))
            .AsNoTracking()
            .ToListAsync(ct);

        foreach (var item in request.Items)
        {
            ProductEntity? product = productsMap.GetValueOrDefault(item.ProductId); //<--- bolja performansa O(n) jer koristi dictionary

            if (product is null)
            {
                throw new MarketNotFoundException($"Proizvod (ID={item.ProductId}) nije pronađen.");
            }

            if (!product.IsEnabled)
            {
                throw new MarketBusinessRuleException("order.product.disabled",
                    $"Proizvod {product.Name} je onemogućen i ne može se naručiti.");
            }

            // The catalog hides products of a disabled category, so they cannot be ordered either.
            if (!product.Category!.IsEnabled)
            {
                throw new MarketBusinessRuleException("order.product.categoryDisabled",
                    $"Proizvod {product.Name} se ne može naručiti jer je njegova kategorija onemogućena.");
            }

            // The chosen option; stays null for a product without options.
            ProductVariantEntity? variant = null;

            if (item.VariantId is not null)
            {
                variant = variants.FirstOrDefault(v => v.Id == item.VariantId && v.ProductId == product.Id);

                // The option does not exist or belongs to another product.
                if (variant is null)
                {
                    throw new MarketNotFoundException($"Opcija (ID={item.VariantId}) proizvoda {product.Name} nije pronađena.");
                }

                if (!variant.IsEnabled)
                {
                    throw new MarketBusinessRuleException("order.variant.disabled",
                        $"Opcija \"{variant.Name}\" proizvoda {product.Name} je onemogućena i ne može se naručiti.");
                }
            }
            else if (variants.Any(v => v.ProductId == product.Id))
            {
                throw new MarketBusinessRuleException("order.variant.required",
                    $"Proizvod {product.Name} ima opcije, pa morate izabrati jednu.");
            }

            // With an option both the price and the stock come from the option.
            decimal unitPrice = variant is null ? product.Price : variant.Price;
            int availableStock = variant is null ? product.StockQuantity : variant.StockQuantity;

            // Stock is only checked here. It is decreased when the order is confirmed (ChangeOrderStatusCommandHandler).
            if (item.Quantity > availableStock)
            {
                string productName = variant is null ? product.Name : $"{product.Name} ({variant.Name})";
                throw new MarketBusinessRuleException("order.product.insufficientStock",
                    $"Nema dovoljno zaliha za proizvod {productName} (dostupno: {availableStock}, traženo: {item.Quantity}).");
            }

            // The biggest discount wins (same rule as in the product list); null when no discount applies.
            // The result is stored on the item, so a later change of the discount does not change this order.
            int? percent = activeDiscounts
                .Where(d => (d.ProductId == null && d.CategoryId == null)
                    || d.ProductId == product.Id
                    || (d.CategoryId != null
                        && (d.CategoryId == product.CategoryId || d.CategoryId == product.Category!.ParentCategoryId)))
                .Max(d => (int?)d.Percent);

            decimal? discountPercent = percent / 100m; // 15 -> 0.15, null stays null

            decimal subtotal = RoundMoney(unitPrice * item.Quantity);
            decimal? discountAmount = discountPercent is null ? null : RoundMoney(subtotal * discountPercent.Value);
            decimal total = RoundMoney(subtotal - (discountAmount ?? 0m));

            var orderItem = new OrderItemEntity
            {
                Order = order,
                ProductId = item.ProductId,
                ProductVariantId = item.VariantId,
                Quantity = item.Quantity,
                UnitPrice = unitPrice,
                Subtotal = subtotal,
                DiscountPercent = discountPercent,
                DiscountAmount = discountAmount,
                Total = total
            };

            ctx.OrderItems.Add(orderItem);
            order.TotalAmount += RoundMoney(orderItem.Total);
        }
        #endregion

        #region Create the payment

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
        #endregion

        #region Remove the ordered items from the cart

        // In the same save as the order: either both happen or none. Items saved for later stay.
        List<CartItemEntity> cartItems = await ctx.CartItems
            .Where(x => x.Cart.MarketUserId == userId && !x.IsSavedForLater && productIds.Contains(x.ProductId))
            .ToListAsync(ct);

        ctx.CartItems.RemoveRange(cartItems
            .Where(x => request.Items.Any(i => i.ProductId == x.ProductId && i.VariantId == x.ProductVariantId)));
        #endregion

        await ctx.SaveChangesAsync(ct);

        return order.Id;
    }

    /// <summary>
    /// Human-readable reference number, e.g. <c>ORD-20261019-1A2B3C4D</c> (date + 8 random hex characters).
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
