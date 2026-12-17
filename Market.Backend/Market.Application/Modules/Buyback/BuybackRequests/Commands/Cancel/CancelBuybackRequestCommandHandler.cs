using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Cancel;

public sealed class CancelBuybackRequestCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CancelBuybackRequestCommand, Unit>
{
    public async Task<Unit> Handle(CancelBuybackRequestCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer cancels their own request; for everybody else (also the staff) it does not exist here.
        var buybackRequest = await ctx.BuybackRequests
            .Include(x => x.Appointment)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"Zahtjev za otkup (ID={request.Id}) nije pronađen.");

        // A completed request cannot be cancelled: the customer was paid and the item belongs to the shop.
        if (buybackRequest.Status != BuybackStatus.Submitted
            && buybackRequest.Status != BuybackStatus.PreApproved
            && buybackRequest.Status != BuybackStatus.AppointmentScheduled)
        {
            throw new MarketBusinessRuleException("buyback.cancel.notAllowed",
                $"Zahtjev {buybackRequest.ReferenceNumber} se više ne može otkazati.");
        }

        buybackRequest.Status = BuybackStatus.Cancelled;

        // The time of a cancelled appointment is free for other customers.
        if (buybackRequest.Appointment is not null)
            buybackRequest.Appointment.Status = AppointmentStatus.Cancelled;

        ctx.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity
        {
            BuybackRequestId = buybackRequest.Id,
            Status = BuybackStatus.Cancelled,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            Note = request.Note.TrimToNull(),
            ChangedByUserId = userId
        });

        // One SaveChanges = one transaction: the status, the appointment and the history are saved together or not at all.
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
