using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Status;

/// <summary>
/// Handler for changing order status
/// </summary>
public class ChangeOrderStatusCommandHandler(
    IAppDbContext db, IAppCurrentUser currentUser, TimeProvider timeProvider, IPaymentGateway paymentGateway)
    : IRequestHandler<ChangeOrderStatusCommand>
{
    public async Task Handle(ChangeOrderStatusCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može mijenjati status narudžbe.");

        var order = await db.Orders
            .Include(o => o.Payment)
            .FirstOrDefaultAsync(o => o.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");

        // Validate status transition
        ValidateStatusTransition(order.Status, request.NewStatus);

        // An old draft can be without a delivery method.
        if (request.NewStatus == OrderStatusType.Confirmed && order.DeliveryMethod is null)
        {
            throw new MarketBusinessRuleException("order.delivery.required",
                $"Narudžba {order.ReferenceNumber} nema način dostave, pa ga prvo izaberite.");
        }

        // The same for an old draft without a payment method.
        if (request.NewStatus == OrderStatusType.Confirmed && order.Payment is null)
        {
            throw new MarketBusinessRuleException("order.payment.required",
                $"Narudžba {order.ReferenceNumber} nema način plaćanja, pa ga kupac prvo mora izabrati.");
        }

        // Cash arrives with the delivery, a card is paid before it. An old order without a payment goes like a card.
        bool isCashOnDelivery = order.Payment?.Method == PaymentMethodType.CashOnDelivery;

        if (request.NewStatus == OrderStatusType.Paid && isCashOnDelivery)
        {
            throw new MarketBusinessRuleException("order.status.cashOnDelivery",
                "Narudžba s pouzećem se naplaćuje pri preuzimanju i postaje plaćena kada se završi.");
        }

        // Only Stripe confirms a card payment (ConfirmOrderPaymentCommandHandler), not the staff.
        if (request.NewStatus == OrderStatusType.Paid && order.Payment is not null)
        {
            throw new MarketBusinessRuleException("order.status.cardPayment",
                "Narudžba s karticom postaje plaćena sama, kada je kupac plati.");
        }

        if (request.NewStatus is OrderStatusType.Shipped or OrderStatusType.Completed
            && order.Status == OrderStatusType.Confirmed
            && !isCashOnDelivery)
        {
            throw new MarketBusinessRuleException("order.status.notPaid",
                "Narudžba mora biti plaćena prije nego što se pošalje ili završi.");
        }

        // Only a courier order is shipped...
        if (request.NewStatus == OrderStatusType.Shipped && order.DeliveryMethod != DeliveryMethodType.Courier)
        {
            throw new MarketBusinessRuleException("order.status.notCourier",
                "Poslati se može samo narudžba s kurirskom dostavom.");
        }

        // ...and it cannot be completed before that.
        if (request.NewStatus == OrderStatusType.Completed
            && order.Status != OrderStatusType.Shipped
            && order.DeliveryMethod == DeliveryMethodType.Courier)
        {
            throw new MarketBusinessRuleException("order.status.notShipped",
                "Narudžba s kurirskom dostavom mora biti poslana prije nego što se završi.");
        }

        // Confirming takes the ordered quantities from the stock.
        if (request.NewStatus == OrderStatusType.Confirmed)
        {
            var items = await db.OrderItems
                .Include(x => x.Product).ThenInclude(x => x!.Category)
                .Include(x => x.ProductVariant)
                .Where(x => x.OrderId == order.Id)
                .ToListAsync(ct);

            var productIds = items.Select(x => x.ProductId).ToList();

            // Which of the ordered products have options.
            var productIdsWithVariants = await db.ProductVariants
                .Where(x => productIds.Contains(x.ProductId))
                .Select(x => x.ProductId)
                .ToListAsync(ct);

            foreach (var item in items)
            {
                var product = item.Product!;
                var variant = item.ProductVariant; // null for a product without options
                var quantity = (int)item.Quantity; // always a whole number, see CreateOrderCommandValidator

                // An old draft can have a product that got its options later.
                if (variant is null && productIdsWithVariants.Contains(product.Id))
                {
                    throw new MarketBusinessRuleException("order.variant.required",
                        $"Proizvod {product.Name} ima opcije, pa prvo u narudžbi izaberite jednu.");
                }

                // The same rules as for a new order: the shop could have disabled the product after it was ordered.
                if (!product.IsEnabled)
                {
                    throw new MarketBusinessRuleException("order.product.disabled",
                        $"Proizvod {product.Name} je onemogućen, pa se narudžba ne može potvrditi.");
                }

                if (!product.Category!.IsEnabled)
                {
                    throw new MarketBusinessRuleException("order.product.categoryDisabled",
                        $"Kategorija proizvoda {product.Name} je onemogućena, pa se narudžba ne može potvrditi.");
                }

                if (variant is not null && !variant.IsEnabled)
                {
                    throw new MarketBusinessRuleException("order.variant.disabled",
                        $"Opcija \"{variant.Name}\" proizvoda {product.Name} je onemogućena, pa se narudžba ne može potvrditi.");
                }

                // Checked again, because the stock could have changed since the order was created.
                var availableStock = variant is null ? product.StockQuantity : variant.StockQuantity;
                if (quantity > availableStock)
                {
                    var productName = variant is null ? product.Name : $"{product.Name} ({variant.Name})";
                    throw new MarketBusinessRuleException("order.product.insufficientStock",
                        $"Nema dovoljno zaliha za proizvod {productName} (dostupno: {availableStock}, traženo: {quantity}).");
                }

                // The stock of the option is a part of the product total, so both go down.
                product.StockQuantity -= quantity;
                if (variant is not null)
                    variant.StockQuantity -= quantity;

                db.StockMovements.Add(new StockMovementEntity
                {
                    ProductId = product.Id,
                    ProductVariantId = item.ProductVariantId,
                    OrderId = order.Id,
                    Type = StockMovementType.Sale,
                    Quantity = -quantity,
                    StockAfter = product.StockQuantity,
                    CreatedByUserId = currentUser.UserId
                });
            }
        }

        // Cancelling returns exactly what this order took. A draft took nothing, so the list is empty.
        if (request.NewStatus == OrderStatusType.Cancelled)
        {
            var sales = await db.StockMovements
                .Include(x => x.Product)
                .Include(x => x.ProductVariant)
                .Where(x => x.OrderId == order.Id && x.Type == StockMovementType.Sale)
                .ToListAsync(ct);

            foreach (var sale in sales)
            {
                var quantity = -sale.Quantity; // a sale is negative, so this is positive

                sale.Product.StockQuantity += quantity;
                if (sale.ProductVariant is not null)
                    sale.ProductVariant.StockQuantity += quantity;

                db.StockMovements.Add(new StockMovementEntity
                {
                    ProductId = sale.ProductId,
                    ProductVariantId = sale.ProductVariantId,
                    OrderId = order.Id,
                    Type = StockMovementType.SaleCancelled,
                    Quantity = quantity,
                    StockAfter = sale.Product.StockQuantity,
                    CreatedByUserId = currentUser.UserId
                });
            }
        }

        // Update status
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        order.Status = request.NewStatus;

        db.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            OrderId = order.Id,
            Status = request.NewStatus,
            ChangedAtUtc = nowUtc,
            Note = request.Note.TrimToNull(),
            ChangedByUserId = currentUser.UserId
        });

        // Cash is paid when the order is completed. The status Paid is set by hand only for old orders without a payment.
        if (request.NewStatus == OrderStatusType.Paid
            || (request.NewStatus == OrderStatusType.Completed && isCashOnDelivery))
        {
            order.PaidAtUtc = nowUtc;

            if (order.Payment is not null)
                order.Payment.Status = PaymentStatusType.Paid;
        }

        // Nobody will pay a cancelled order. A payment that is already paid stays as it is until the money is refunded.
        if (request.NewStatus == OrderStatusType.Cancelled && order.Payment?.Status == PaymentStatusType.Pending)
        {
            // The customer must not be able to pay a cancelled order on a page that is still open.
            if (order.Payment.StripeSessionId is not null
                && !await paymentGateway.ClosePageAsync(order.Payment.StripeSessionId, ct))
            {
                throw new MarketBusinessRuleException("order.payment.processing",
                    $"Kupac je upravo platio narudžbu {order.ReferenceNumber}. Sačekajte potvrdu uplate, pa pokušajte ponovo.");
            }

            order.Payment.Status = PaymentStatusType.Cancelled;
        }

        // The payment is saved with every status, because its Method is a concurrency token: if the customer
        // changed cash to a card in the meantime, this save fails (409) and nothing is shipped unpaid.
        if (order.Payment is not null)
            order.Payment.ModifiedAtUtc = nowUtc;

        // One SaveChanges = one transaction: the status, its history, the payment, the stock and the movements are saved together or not at all.
        await db.SaveChangesAsync(ct);
    }

    private static void ValidateStatusTransition(OrderStatusType current, OrderStatusType next)
    {
        // Define valid transitions
        var validTransitions = new Dictionary<OrderStatusType, OrderStatusType[]>
        {
            { OrderStatusType.Draft, new[] { OrderStatusType.Confirmed, OrderStatusType.Cancelled } },
            { OrderStatusType.Confirmed, new[] { OrderStatusType.Paid, OrderStatusType.Shipped, OrderStatusType.Completed, OrderStatusType.Cancelled } }, // depends on the payment method
            { OrderStatusType.Paid, new[] { OrderStatusType.Shipped, OrderStatusType.Completed, OrderStatusType.Cancelled } },
            { OrderStatusType.Shipped, new[] { OrderStatusType.Completed, OrderStatusType.Cancelled } }, // cancelled = the parcel came back
            { OrderStatusType.Completed, Array.Empty<OrderStatusType>() },
            { OrderStatusType.Cancelled, Array.Empty<OrderStatusType>() }
        };

        if (!validTransitions.ContainsKey(current))
        {
            throw new MarketBusinessRuleException("order.status.unknown", $"Nepoznat trenutni status: {current}.");
        }

        if (!validTransitions[current].Contains(next))
        {
            throw new MarketBusinessRuleException("order.status.invalidTransition",
                $"Status se ne može promijeniti iz {current} u {next}. " +
                $"Dozvoljeni prelazi: {string.Join(", ", validTransitions[current])}.");
        }
    }
}
