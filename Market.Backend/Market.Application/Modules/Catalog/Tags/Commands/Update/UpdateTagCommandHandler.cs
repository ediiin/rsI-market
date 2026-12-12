namespace Market.Application.Modules.Catalog.Tags.Commands.Update;

public sealed class UpdateTagCommandHandler(IAppDbContext ctx) : IRequestHandler<UpdateTagCommand, Unit>
{
    public async Task<Unit> Handle(UpdateTagCommand request, CancellationToken ct)
    {
        // Rule 1: the tag must exist → 404.
        var tag = await ctx.Tags
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if (tag is null)
            throw new MarketNotFoundException($"Tag (ID={request.Id}) nije pronađen.");

        // Rule 2: the name is unique, case-insensitive → 409.
        // The tag being edited is skipped, otherwise "Wireless" → "WIRELESS" would be a "duplicate" of itself.
        var name = request.Name.Trim();
        var normalized = name.ToLower();

        var nameExists = await ctx.Tags
            .AnyAsync(x => x.Id != request.Id && x.Name.ToLower() == normalized, ct);

        if (nameExists)
            throw new MarketConflictException($"Tag \"{name}\" već postoji.");

        tag.Name = name;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
