using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Reject;

public sealed class RejectBuybackRequestCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RejectBuybackRequestCommand, Unit>
{
    public async Task<Unit> Handle(RejectBuybackRequestCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može pregledati zahtjev za otkup.");

        var buybackRequest = await ctx.BuybackRequests
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"Zahtjev za otkup (ID={request.Id}) nije pronađen.");

        // Rule: the staff can also sell to the shop, but somebody else has to review that request.
        if (buybackRequest.MarketUserId == currentUser.UserId)
            throw new MarketBusinessRuleException("buyback.review.ownRequest",
                "Ne možete pregledati svoj zahtjev za otkup.");

        // Rule: only a request that waits for a review.
        if (buybackRequest.Status != BuybackStatus.Submitted)
            throw new MarketBusinessRuleException("buyback.review.notSubmitted",
                $"Zahtjev {buybackRequest.ReferenceNumber} je već pregledan ili otkazan.");

        buybackRequest.Status = BuybackStatus.Rejected;

        ctx.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity
        {
            BuybackRequestId = buybackRequest.Id,
            Status = BuybackStatus.Rejected,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            Note = request.Reason.Trim(),
            ChangedByUserId = currentUser.UserId
        });

        // Status is a concurrency token: if another employee was faster, this save fails (409).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
