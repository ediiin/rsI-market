using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Decline;

public sealed class DeclineB2BQuoteCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<DeclineB2BQuoteCommand, Unit>
{
    public async Task<Unit> Handle(DeclineB2BQuoteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer declines their own offer; for everybody else (also the staff) it does not exist here.
        var quote = await ctx.B2BQuotes
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"B2B zahtjev (ID={request.Id}) nije pronađen.");

        // An expired offer can also be declined, so the request does not stay open.
        if (quote.Status != B2BQuoteStatus.Offered)
            throw new MarketBusinessRuleException("b2b.quote.decline.notAllowed",
                $"Zahtjev {quote.ReferenceNumber} nema ponudu koja čeka vaš odgovor.");

        quote.Status = B2BQuoteStatus.Declined;

        ctx.B2BQuoteStatusHistories.Add(new B2BQuoteStatusHistoryEntity
        {
            B2BQuoteId = quote.Id,
            Status = B2BQuoteStatus.Declined,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            Note = request.Note.TrimToNull(),
            ChangedByUserId = userId
        });

        // Status is a concurrency token: if the offer was accepted in the meantime, this save fails (409).
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
