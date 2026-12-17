using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.RejectAfterAppointment;

public sealed class RejectAfterAppointmentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RejectAfterAppointmentCommand, Unit>
{
    public async Task<Unit> Handle(RejectAfterAppointmentCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može odbiti zahtjev za otkup.");

        var buybackRequest = await ctx.BuybackRequests
            .Include(x => x.Appointment)
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"Zahtjev za otkup (ID={request.Id}) nije pronađen.");

        // Rule 1: the staff can also sell to the shop, but somebody else has to decide about that request.
        if (buybackRequest.MarketUserId == currentUser.UserId)
            throw new MarketBusinessRuleException("buyback.review.ownRequest",
                "Ne možete pregledati svoj zahtjev za otkup.");

        // Rule 2: only a request with a scheduled appointment. A submitted one has its own endpoint (reject).
        if (buybackRequest.Status != BuybackStatus.AppointmentScheduled || buybackRequest.Appointment is null)
            throw new MarketBusinessRuleException("buyback.rejectAfterAppointment.notScheduled",
                $"Zahtjev {buybackRequest.ReferenceNumber} nema zakazan termin.");

        // Rule 3: before the appointment the customer still has time to come.
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        if (buybackRequest.Appointment.StartsAtUtc > nowUtc)
            throw new MarketBusinessRuleException("buyback.rejectAfterAppointment.notStarted",
                "Zahtjev se može odbiti tek kad termin počne.");

        buybackRequest.Status = BuybackStatus.Rejected;
        buybackRequest.Appointment.Status = AppointmentStatus.Cancelled;

        ctx.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity
        {
            BuybackRequestId = buybackRequest.Id,
            Status = BuybackStatus.Rejected,
            ChangedAtUtc = nowUtc,
            Note = request.Reason.Trim(),
            ChangedByUserId = currentUser.UserId
        });

        // If the customer chose a new time in the meantime, this save fails (409, concurrency token on the appointment).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
