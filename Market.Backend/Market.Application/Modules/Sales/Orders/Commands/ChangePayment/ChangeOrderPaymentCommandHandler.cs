using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.ChangePayment;

public sealed class ChangeOrderPaymentCommandHandler(
    IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider,
    ICurrencyConverter currencyConverter, IPaymentGateway paymentGateway)
    : IRequestHandler<ChangeOrderPaymentCommand, Unit>
{
    public async Task<Unit> Handle(ChangeOrderPaymentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer decides how to pay; for everybody else (also the staff) the order does not exist here.
        var order = await ctx.Orders
            .Include(x => x.Payment)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");

        // Rule: only before the order is shipped and while the payment waits. A paid amount and rate never change.
        if ((order.Status != OrderStatusType.Draft && order.Status != OrderStatusType.Confirmed)
            || (order.Payment is not null && order.Payment.Status != PaymentStatusType.Pending))
        {
            throw new MarketBusinessRuleException("order.payment.notAllowed",
                $"Plaćanje narudžbe {order.ReferenceNumber} se više ne može promijeniti.");
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        // The rate valid now, not the one from the time of the order.
        var conversion = await currencyConverter.ConvertAsync(
            order.TotalAmount, PaymentEntity.Constraints.BaseCurrencyCode, request.CurrencyCode!, nowUtc, ct);

        int currencyId = await ctx.Currencies
            .Where(x => x.Code == conversion.To)
            .Select(x => x.Id)
            .FirstAsync(ct);

        // An open payment page still has the old amount, so it is closed first.
        if (order.Payment?.StripeSessionId is not null
            && !await paymentGateway.ClosePageAsync(order.Payment.StripeSessionId, ct))
        {
            throw new MarketBusinessRuleException("order.payment.processing",
                $"Narudžba {order.ReferenceNumber} je već plaćena karticom i čeka se potvrda uplate.");
        }

        // An order from the time before payments gets its payment here.
        if (order.Payment is null)
            order.Payment = new PaymentEntity { Status = PaymentStatusType.Pending };

        order.Payment.Method = request.PaymentMethod!.Value;
        order.Payment.CurrencyId = currencyId;
        order.Payment.Amount = conversion.ConvertedAmount;
        order.Payment.ExchangeRate = conversion.ToRateToBase;

        // The order is saved too, because its Status is a concurrency token: if an employee
        // shipped the order in the meantime, this save fails (409).
        order.ModifiedAtUtc = nowUtc;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
