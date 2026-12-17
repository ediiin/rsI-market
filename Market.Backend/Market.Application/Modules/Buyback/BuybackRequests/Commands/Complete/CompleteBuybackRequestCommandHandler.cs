using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Complete;

public sealed class CompleteBuybackRequestCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CompleteBuybackRequestCommand, Unit>
{
    public async Task<Unit> Handle(CompleteBuybackRequestCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može završiti otkup.");

        var buybackRequest = await ctx.BuybackRequests
            .Include(x => x.Appointment)
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"Zahtjev za otkup (ID={request.Id}) nije pronađen.");

        // Rule 1: the staff can also sell to the shop, but nobody sets the price and pays themselves.
        if (buybackRequest.MarketUserId == userId)
            throw new MarketBusinessRuleException("buyback.complete.ownRequest",
                "Ne možete završiti svoj zahtjev za otkup.");

        // Rule 2: only a request with a scheduled appointment. The customer can come earlier, so the time is not checked.
        if (buybackRequest.Status != BuybackStatus.AppointmentScheduled || buybackRequest.Appointment is null)
            throw new MarketBusinessRuleException("buyback.complete.notScheduled",
                $"Zahtjev {buybackRequest.ReferenceNumber} nema zakazan termin.");

        buybackRequest.Status = BuybackStatus.Completed;
        buybackRequest.Appointment.Status = AppointmentStatus.Completed;

        ctx.BuybackAppraisals.Add(new BuybackAppraisalEntity
        {
            BuybackRequestId = buybackRequest.Id,
            AppraisedByUserId = userId,
            ConditionGrade = request.ConditionGrade,
            FinalPrice = request.FinalPrice,
            PayoutMethod = request.PayoutMethod,
            Note = request.Note.TrimToNull()
        });

        ctx.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity
        {
            BuybackRequestId = buybackRequest.Id,
            Status = BuybackStatus.Completed,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            ChangedByUserId = userId
        });

        // One SaveChanges = one transaction. If the request or the appointment was changed in the meantime, the save fails (409).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
