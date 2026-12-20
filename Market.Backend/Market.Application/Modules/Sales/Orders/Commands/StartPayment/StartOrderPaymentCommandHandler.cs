using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.StartPayment;

public sealed class StartOrderPaymentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, IPaymentGateway paymentGateway)
    : IRequestHandler<StartOrderPaymentCommand, StartOrderPaymentCommandDto>
{
    public async Task<StartOrderPaymentCommandDto> Handle(StartOrderPaymentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer pays; for everybody else (also the staff) the order does not exist here.
        var order = await ctx.Orders
            .Include(x => x.Payment).ThenInclude(x => x!.Currency)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");

        if (order.Payment is null || order.Payment.Method != PaymentMethodType.Card)
        {
            throw new MarketBusinessRuleException("order.payment.notCard",
                $"Za narudžbu {order.ReferenceNumber} nije izabrano plaćanje karticom.");
        }

        // Rule: the order is paid after it is confirmed, because only then its products are reserved.
        if (order.Status != OrderStatusType.Confirmed || order.Payment.Status != PaymentStatusType.Pending)
        {
            throw new MarketBusinessRuleException("order.payment.notConfirmed",
                $"Narudžba {order.ReferenceNumber} se može platiti samo kada je potvrđena i još nije plaćena.");
        }

        // The customer already opened a page: use it again while it is open.
        if (order.Payment.StripeSessionId is not null)
        {
            var existingPage = await paymentGateway.GetPageAsync(order.Payment.StripeSessionId, ct);

            if (existingPage.IsPaid)
            {
                throw new MarketBusinessRuleException("order.payment.processing",
                    $"Narudžba {order.ReferenceNumber} je plaćena i čeka se potvrda uplate.");
            }

            if (existingPage.Url is not null)
                return new StartOrderPaymentCommandDto { Url = existingPage.Url };
        }

        // The first page, or the old one has expired.
        var page = await paymentGateway.CreatePageAsync(
            order.Id, order.ReferenceNumber, order.Payment.Amount, order.Payment.Currency.Code, ct);

        // If this save fails, the customer never gets the address, so the new page cannot be paid.
        order.Payment.StripeSessionId = page.SessionId;
        await ctx.SaveChangesAsync(ct);

        return new StartOrderPaymentCommandDto { Url = page.Url! };
    }
}
