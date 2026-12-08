namespace Market.Application.Modules.Identity.UserAddresses.Commands.Delete;

public sealed class DeleteUserAddressCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<DeleteUserAddressCommand, Unit>
{
    public async Task<Unit> Handle(DeleteUserAddressCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var entity = await ctx.UserAddresses
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct);

        if (entity is null)
            throw new MarketNotFoundException($"Adresa (ID={request.Id}) nije pronađena.");

        var wasDefault = entity.IsDefault;

        // Soft delete (DatabaseContext turns Remove into IsDeleted = true).
        ctx.UserAddresses.Remove(entity);
        await ctx.SaveChangesAsync(ct);

        // Rule: if the default address was deleted, the newest remaining address becomes the default.
        if (wasDefault)
        {
            var next = await ctx.UserAddresses
                .Where(x => x.MarketUserId == userId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(ct);

            if (next is not null)
            {
                next.IsDefault = true;
                await ctx.SaveChangesAsync(ct);
            }
        }

        return Unit.Value;
    }
}
