using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.RefundPayment;

public sealed class RefundOrderPaymentCommandHandler(IAppDbContext ctx, TimeProvider timeProvider, IPaymentGateway paymentGateway)
    : IRequestHandler<RefundOrderPaymentCommand, Unit>
{
    public async Task<Unit> Handle(RefundOrderPaymentCommand request, CancellationToken ct)
    {
        var order = await ctx.Orders
            .Include(x => x.Payment)
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");

        // Rule: the money goes back only when the order is cancelled; cancelling also returned the stock.
        if (order.Status != OrderStatusType.Cancelled)
        {
            throw new MarketBusinessRuleException("order.refund.notCancelled",
                $"Novac se vraća tek kada je narudžba {order.ReferenceNumber} otkazana.");
        }

        if (order.Payment?.Status == PaymentStatusType.Refunded)
        {
            throw new MarketBusinessRuleException("order.refund.alreadyRefunded",
                $"Novac za narudžbu {order.ReferenceNumber} je već vraćen.");
        }

        // Cash on delivery is paid only when the order is completed, and a completed order cannot be cancelled.
        if (order.Payment is null
            || order.Payment.Method != PaymentMethodType.Card
            || order.Payment.Status != PaymentStatusType.Paid
            || order.Payment.StripePaymentIntentId is null)
        {
            throw new MarketBusinessRuleException("order.refund.notPaidByCard",
                $"Narudžba {order.ReferenceNumber} nije plaćena karticom, pa nema šta vratiti.");
        }

        // Stripe first, then our save. If the save fails, the next click gets the same refund from Stripe
        // (same key), so the money still goes back only once.
        var refundId = await paymentGateway.RefundAsync(order.Payment.StripePaymentIntentId, order.Payment.Amount, ct);

        // Status is a concurrency token: of two simultaneous clicks only one is saved, the other gets 409.
        order.Payment.Status = PaymentStatusType.Refunded;
        order.Payment.RefundedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        order.Payment.StripeRefundId = refundId;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
