namespace Market.Application.Modules.Identity.UserAddresses.Commands.Create;

public sealed class CreateUserAddressCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<CreateUserAddressCommand, int>
{
    public async Task<int> Handle(CreateUserAddressCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Rule: at most MaxAddressesPerUser addresses per user.
        var count = await ctx.UserAddresses.CountAsync(x => x.MarketUserId == userId, ct);
        if (count >= UserAddressEntity.Constraints.MaxAddressesPerUser)
            throw new MarketBusinessRuleException("userAddress.limitReached",
                $"Možete imati najviše {UserAddressEntity.Constraints.MaxAddressesPerUser} adresa.");

        // Rule: the first address is always the default one.
        var isDefault = request.IsDefault || count == 0;

        if (isDefault)
        {
            // Only one default address per user: switch off the old default first.
            // Saved separately so the unique index (one default per user) never sees two defaults.
            var oldDefaults = await ctx.UserAddresses
                .Where(x => x.MarketUserId == userId && x.IsDefault)
                .ToListAsync(ct);

            foreach (var old in oldDefaults)
                old.IsDefault = false;

            await ctx.SaveChangesAsync(ct);
        }

        var entity = new UserAddressEntity
        {
            MarketUserId = userId,
            Label = request.Label.Trim(),
            RecipientName = request.RecipientName.Trim(),
            Phone = request.Phone.TrimToNull(),
            Street = request.Street.Trim(),
            City = request.City.Trim(),
            PostalCode = request.PostalCode.Trim(),
            Country = request.Country.Trim(),
            IsDefault = isDefault
        };

        ctx.UserAddresses.Add(entity);
        await ctx.SaveChangesAsync(ct);

        return entity.Id;
    }
}
