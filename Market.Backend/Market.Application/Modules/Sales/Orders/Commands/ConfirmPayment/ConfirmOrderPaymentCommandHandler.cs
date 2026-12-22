using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.ConfirmPayment;

/// <summary>
/// The only place where a card payment becomes paid. Nobody is logged in here: the signature proves
/// that the message comes from Stripe. After any error Stripe sends the same message again later.
/// </summary>
public sealed class ConfirmOrderPaymentCommandHandler(IAppDbContext ctx, TimeProvider timeProvider, IPaymentGateway paymentGateway)
    : IRequestHandler<ConfirmOrderPaymentCommand, Unit>
{
    public async Task<Unit> Handle(ConfirmOrderPaymentCommand request, CancellationToken ct)
    {
        // An invalid signature throws here (401), before anything is read from the database.
        var completed = paymentGateway.ReadWebhook(request.Payload, request.Signature);

        // Stripe also sends messages we do not need.
        if (completed is null)
            return Unit.Value;

        var payment = await ctx.Payments
            .Include(x => x.Order)
            .Include(x => x.Currency)
            .FirstOrDefaultAsync(x => x.StripeSessionId == completed.SessionId, ct)
            ?? throw new MarketNotFoundException("Uplata za ovu Stripe stranicu nije pronađena.");

        // Stripe can send the same message more than once, also after the money was refunded; the second one changes nothing.
        if (payment.Status is PaymentStatusType.Paid or PaymentStatusType.Refunded)
            return Unit.Value;

        if (payment.Status != PaymentStatusType.Pending
            || payment.Order.Status != OrderStatusType.Confirmed
            || payment.Amount != completed.Amount
            || payment.Currency.Code != completed.CurrencyCode)
        {
            throw new MarketBusinessRuleException("order.payment.mismatch",
                $"Uplata ne odgovara narudžbi {payment.Order.ReferenceNumber}.");
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        payment.Status = PaymentStatusType.Paid;
        payment.StripePaymentIntentId = completed.PaymentIntentId;
        payment.Order.Status = OrderStatusType.Paid;
        payment.Order.PaidAtUtc = nowUtc;

        ctx.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            OrderId = payment.OrderId,
            Status = OrderStatusType.Paid,
            ChangedAtUtc = nowUtc,
            Note = "Plaćeno karticom.",
            ChangedByUserId = null // no user, the message came from Stripe
        });

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
