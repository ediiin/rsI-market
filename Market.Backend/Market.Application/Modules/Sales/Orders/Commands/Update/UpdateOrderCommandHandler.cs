using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Update;

public class UpdateOrderCommandHandler(
    IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider, ICurrencyConverter currencyConverter)
    : IRequestHandler<UpdateOrderCommand, int>
{
    public async Task<int> Handle(UpdateOrderCommand request, CancellationToken ct)
    {
        // Input format (items not empty, quantities, duplicates) is checked by UpdateOrderCommandValidator.

        #region Querying existing order and set basic properties
        var q = ctx.Orders
            .Where(x => x.Id == request.Id);

        if (!currentUser.IsAdmin)
        {
            q = q.Where(x => x.MarketUserId == currentUser.UserId);
        }

        var order = await q
            .Include(x => x.Payment).ThenInclude(x => x!.Currency)
            .FirstOrDefaultAsync(ct);

        if (order is null)
            throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");

        if (order.Status != OrderStatusType.Draft)
            throw new MarketBusinessRuleException("order.update.notDraft",
                $"Narudžba {order.ReferenceNumber} se ne može mijenjati jer nije u statusu Draft.");

        // Rule: a B2B order keeps the agreed prices; a change would calculate them again from the catalog.
        if (order.B2BQuoteId is not null)
            throw new MarketBusinessRuleException("order.update.b2b",
                $"Narudžba {order.ReferenceNumber} je napravljena iz B2B ponude i ne može se mijenjati.");

        order.Note = request.Note;
        #endregion

        #region Set the delivery

        // Without a delivery method in the request the delivery stays as it is.
        if (request.DeliveryMethod == DeliveryMethodType.Courier)
        {
            // The address must belong to the customer of the order (the administrator can also change the order).
            var address = await ctx.UserAddresses
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == request.AddressId && x.MarketUserId == order.MarketUserId, ct)
                ?? throw new MarketNotFoundException($"Adresa (ID={request.AddressId}) nije pronađena.");

            // The address is copied, so a later change or delete does not change this order.
            order.DeliveryMethod = DeliveryMethodType.Courier;
            order.DeliveryRecipientName = address.RecipientName;
            order.DeliveryPhone = address.Phone;
            order.DeliveryStreet = address.Street;
            order.DeliveryCity = address.City;
            order.DeliveryPostalCode = address.PostalCode;
            order.DeliveryCountry = address.Country;

            // The price valid now is copied too: a later change in the settings does not change this order.
            order.DeliveryPrice = await ctx.ShopSettings.Select(x => x.CourierPrice).SingleAsync(ct);
        }
        else if (request.DeliveryMethod == DeliveryMethodType.StorePickup)
        {
            order.DeliveryMethod = DeliveryMethodType.StorePickup;
            order.DeliveryRecipientName = null;
            order.DeliveryPhone = null;
            order.DeliveryStreet = null;
            order.DeliveryCity = null;
            order.DeliveryPostalCode = null;
            order.DeliveryCountry = null;
            order.DeliveryPrice = 0m;
        }

        // The total starts with the delivery price, the items are added below.
        order.TotalAmount = order.DeliveryPrice;
        #endregion

        #region Query existing order items

        List<OrderItemEntity> exisingOrderItems = await ctx.OrderItems
                   .Where(oi => oi.OrderId == order.Id)
                   //.AsNoTracking() // ne smije biti AsNoTracking jer želimo update orderItema
                   .ToListAsync(ct); //<--- prihvatljivo za peformanse: jedan (1) sql upit za sve iteme

        Dictionary<int, OrderItemEntity> exisingOrderItemsMap = exisingOrderItems.ToDictionary(x => x.Id); //mapa postojecih itema po ID-u

        #endregion

        #region Delete order items that are not in the API request

        var itemsToDelete = exisingOrderItems
            .Where(oi => request.Items.All(ri => ri.Id != oi.Id))
            .ToList();

        ctx.OrderItems.RemoveRange(itemsToDelete);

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

        #region Querying existing or create order items and calculate totals

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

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
            OrderItemEntity? orderItem = null;

            //jel insert
            if (item.Id == 0)
            {
                // insert logic
                orderItem = new OrderItemEntity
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
            }
            else
            {
                //update logic

                //orderItem = orderItems
                //    .Where(oi => oi.Id == item.Id) // ovo je O(n2)
                //    .FirstOrDefault(); //<--- nije kriticno za peformanse: ovo nije sql upit !!

                orderItem = exisingOrderItemsMap.GetValueOrDefault(item.Id); //<--- bolja performansa O(1) jer koristi dictionary

                if (orderItem is null)
                {
                    throw new MarketNotFoundException($"Stavka narudžbe (ID={item.Id}) nije pronađena u narudžbi (ID={order.Id}).");
                }

                //orderItem.OrderId = order.Id; // ne moze se menjati

                // The product (and option) of an existing item may be changed. The new product was checked above
                // (exists, enabled, enough stock) like the product of a new item, and the price below
                // is the current price of the new product.
                orderItem.ProductId = item.ProductId;
                orderItem.ProductVariantId = item.VariantId;
                orderItem.Quantity = item.Quantity;
                orderItem.UnitPrice = unitPrice;
                orderItem.Subtotal = subtotal;
                orderItem.DiscountPercent = discountPercent;
                orderItem.DiscountAmount = discountAmount;
                orderItem.Total = total;
            }

            order.TotalAmount += RoundMoney(orderItem.Total);
        }
        #endregion

        #region Update the payment

        // The payment follows the new total, with the rate valid now. An old order can be without a payment.
        if (order.Payment is not null)
        {
            var conversion = await currencyConverter.ConvertAsync(
                order.TotalAmount, PaymentEntity.Constraints.BaseCurrencyCode, order.Payment.Currency.Code, nowUtc, ct);

            order.Payment.Amount = conversion.ConvertedAmount;
            order.Payment.ExchangeRate = conversion.ToRateToBase;
        }
        #endregion

        // When only the items change and the total stays the same, EF would not save the order itself.
        // Setting the time saves it every time: if an employee confirms the order at the same moment, the later save fails (409).
        order.ModifiedAtUtc = nowUtc;

        await ctx.SaveChangesAsync(ct);

        return order.Id;
    }
    private static decimal RoundMoney(decimal value)
    {
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}