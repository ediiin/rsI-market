using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Cancel;

public sealed class CancelB2BQuoteCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CancelB2BQuoteCommand, Unit>
{
    public async Task<Unit> Handle(CancelB2BQuoteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer cancels their own request; for everybody else (also the staff) it does not exist here.
        var quote = await ctx.B2BQuotes
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"B2B zahtjev (ID={request.Id}) nije pronađen.");

        // After an offer the company declines it instead (next steps of the flow).
        if (quote.Status != B2BQuoteStatus.Submitted)
            throw new MarketBusinessRuleException("b2b.quote.cancel.notAllowed",
                $"Zahtjev {quote.ReferenceNumber} se više ne može otkazati.");

        quote.Status = B2BQuoteStatus.Cancelled;

        ctx.B2BQuoteStatusHistories.Add(new B2BQuoteStatusHistoryEntity
        {
            B2BQuoteId = quote.Id,
            Status = B2BQuoteStatus.Cancelled,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            Note = request.Note.TrimToNull(),
            ChangedByUserId = userId
        });

        // Status is a concurrency token: if an employee made an offer in the meantime, this save fails (409).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
