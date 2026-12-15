using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Status;

/// <summary>
/// Handler for changing order status
/// </summary>
public class ChangeOrderStatusCommandHandler(IAppDbContext db, IAppCurrentUser currentUser) : IRequestHandler<ChangeOrderStatusCommand>
{
    public async Task Handle(ChangeOrderStatusCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Admin" policy.
        if (!currentUser.IsAdmin)
            throw new MarketForbiddenException("Samo administrator može mijenjati status narudžbe.");

        var order = await db.Orders
            .FirstOrDefaultAsync(o => o.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");

        // Validate status transition
        ValidateStatusTransition(order.Status, request.NewStatus);

        // Confirming takes the ordered quantities from the stock.
        if (request.NewStatus == OrderStatusType.Confirmed)
        {
            var items = await db.OrderItems
                .Include(x => x.Product)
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

                // Checked again, because the stock could have changed since the order was created.
                var availableStock = variant is null ? product.StockQuantity : variant.StockQuantity;
                if (quantity > availableStock)
                {
                    throw new MarketBusinessRuleException("order.product.insufficientStock",
                        $"Nema dovoljno zaliha za proizvod {product.Name} (dostupno: {availableStock}, traženo: {quantity}).");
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
        order.Status = request.NewStatus;

        // If marking as paid, set paid date
        if (request.NewStatus == OrderStatusType.Paid && !order.PaidAtUtc.HasValue)
        {
            order.PaidAtUtc = DateTime.UtcNow;
        }

        // One SaveChanges = one transaction: the status, the stock and the movements are saved together or not at all.
        await db.SaveChangesAsync(ct);
    }

    private static void ValidateStatusTransition(OrderStatusType current, OrderStatusType next)
    {
        // Define valid transitions
        var validTransitions = new Dictionary<OrderStatusType, OrderStatusType[]>
        {
            { OrderStatusType.Draft, new[] { OrderStatusType.Confirmed, OrderStatusType.Cancelled } },
            { OrderStatusType.Confirmed, new[] { OrderStatusType.Paid, OrderStatusType.Cancelled } },
            { OrderStatusType.Paid, new[] { OrderStatusType.Completed, OrderStatusType.Cancelled } },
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
