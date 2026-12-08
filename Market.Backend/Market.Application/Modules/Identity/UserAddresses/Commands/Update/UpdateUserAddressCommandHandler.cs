namespace Market.Application.Modules.Identity.UserAddresses.Commands.Update;

public sealed class UpdateUserAddressCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<UpdateUserAddressCommand, Unit>
{
    public async Task<Unit> Handle(UpdateUserAddressCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Another user's address is also "not found", so the API does not reveal which ids exist.
        var entity = await ctx.UserAddresses
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct);

        if (entity is null)
            throw new MarketNotFoundException($"Adresa (ID={request.Id}) nije pronađena.");

        // Rule: the default address cannot be switched off; another address has to become default instead.
        if (entity.IsDefault && !request.IsDefault)
            throw new MarketBusinessRuleException("userAddress.default.cannotUnset",
                "Zadana adresa se ne može isključiti. Postavite drugu adresu kao zadanu.");

        if (request.IsDefault && !entity.IsDefault)
        {
            // Switch off the old default first (saved separately because of the unique index).
            var oldDefaults = await ctx.UserAddresses
                .Where(x => x.MarketUserId == userId && x.IsDefault)
                .ToListAsync(ct);

            foreach (var old in oldDefaults)
                old.IsDefault = false;

            await ctx.SaveChangesAsync(ct);

            entity.IsDefault = true;
        }

        entity.Label = request.Label.Trim();
        entity.RecipientName = request.RecipientName.Trim();
        entity.Phone = request.Phone.TrimToNull();
        entity.Street = request.Street.Trim();
        entity.City = request.City.Trim();
        entity.PostalCode = request.PostalCode.Trim();
        entity.Country = request.Country.Trim();

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
