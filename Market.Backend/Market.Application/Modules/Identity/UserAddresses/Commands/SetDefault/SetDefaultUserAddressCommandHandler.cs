namespace Market.Application.Modules.Identity.UserAddresses.Commands.SetDefault;

public sealed class SetDefaultUserAddressCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<SetDefaultUserAddressCommand, Unit>
{
    public async Task<Unit> Handle(SetDefaultUserAddressCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var entity = await ctx.UserAddresses
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct);

        if (entity is null)
            throw new MarketNotFoundException($"Adresa (ID={request.Id}) nije pronađena.");

        // Already the default: nothing to do (idempotent).
        if (entity.IsDefault)
            return Unit.Value;

        // Switch off the old default first (saved separately because of the unique index).
        var oldDefaults = await ctx.UserAddresses
            .Where(x => x.MarketUserId == userId && x.IsDefault)
            .ToListAsync(ct);

        foreach (var old in oldDefaults)
            old.IsDefault = false;

        await ctx.SaveChangesAsync(ct);

        entity.IsDefault = true;
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
