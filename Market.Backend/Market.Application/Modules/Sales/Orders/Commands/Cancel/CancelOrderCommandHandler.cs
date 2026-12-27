using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Cancel;

public sealed class CancelOrderCommandHandler(
    IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider, IPaymentGateway paymentGateway)
    : IRequestHandler<CancelOrderCommand, Unit>
{
    public async Task<Unit> Handle(CancelOrderCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer cancels their own order here; the staff uses ChangeOrderStatusCommand.
        var order = await ctx.Orders
            .Include(x => x.Payment)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");

        // Rule: a paid order needs a refund and a shipped one is already on the way, so only the shop can cancel them.
        if (order.Status != OrderStatusType.Draft && order.Status != OrderStatusType.Confirmed)
            throw new MarketBusinessRuleException("order.cancel.notAllowed",
                $"Narudžba {order.ReferenceNumber} se više ne može otkazati. " +
                "Možete otkazati samo narudžbu koja nije plaćena ni poslana.");

        // Returns exactly what this order took. A draft took nothing, so the list is empty.
        var sales = await ctx.StockMovements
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

            ctx.StockMovements.Add(new StockMovementEntity
            {
                ProductId = sale.ProductId,
                ProductVariantId = sale.ProductVariantId,
                OrderId = order.Id,
                Type = StockMovementType.SaleCancelled,
                Quantity = quantity,
                StockAfter = sale.Product.StockQuantity,
                CreatedByUserId = userId
            });
        }

        // An old order can be without a payment.
        if (order.Payment is not null)
        {
            // The customer must not be able to pay a cancelled order on a page that is still open.
            if (order.Payment.StripeSessionId is not null
                && !await paymentGateway.ClosePageAsync(order.Payment.StripeSessionId, ct))
            {
                throw new MarketBusinessRuleException("order.payment.processing",
                    $"Narudžba {order.ReferenceNumber} je plaćena i čeka se potvrda uplate, pa je ne možete otkazati.");
            }

            order.Payment.Status = PaymentStatusType.Cancelled;
        }

        order.Status = OrderStatusType.Cancelled;

        ctx.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            OrderId = order.Id,
            Status = OrderStatusType.Cancelled,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            Note = request.Note.TrimToNull(),
            ChangedByUserId = userId
        });

        // Status is a concurrency token: if the order was shipped or paid in the meantime, this save fails (409).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
