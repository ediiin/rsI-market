using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Reject;

public sealed class RejectB2BQuoteCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RejectB2BQuoteCommand, Unit>
{
    public async Task<Unit> Handle(RejectB2BQuoteCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može odbiti B2B zahtjev.");

        var quote = await ctx.B2BQuotes
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"B2B zahtjev (ID={request.Id}) nije pronađen.");

        // Rule: the staff can also send a request, but somebody else has to review it.
        if (quote.MarketUserId == currentUser.UserId)
            throw new MarketBusinessRuleException("b2b.review.ownRequest",
                "Ne možete pregledati svoj B2B zahtjev.");

        // Rule: only a request that waits for a review.
        if (quote.Status != B2BQuoteStatus.Submitted)
            throw new MarketBusinessRuleException("b2b.review.notSubmitted",
                $"Zahtjev {quote.ReferenceNumber} je već pregledan ili otkazan.");

        quote.Status = B2BQuoteStatus.Rejected;

        ctx.B2BQuoteStatusHistories.Add(new B2BQuoteStatusHistoryEntity
        {
            B2BQuoteId = quote.Id,
            Status = B2BQuoteStatus.Rejected,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            Note = request.Reason.Trim(),
            ChangedByUserId = currentUser.UserId
        });

        // Status is a concurrency token: if another employee or the company was faster, this save fails (409).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
