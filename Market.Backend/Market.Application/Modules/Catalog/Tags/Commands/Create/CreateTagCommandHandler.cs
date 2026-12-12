namespace Market.Application.Modules.Catalog.Tags.Commands.Create;

public sealed class CreateTagCommandHandler(IAppDbContext ctx) : IRequestHandler<CreateTagCommand, int>
{
    public async Task<int> Handle(CreateTagCommand request, CancellationToken ct)
    {
        // Rule: the name is unique, case-insensitive → 409.
        // The unique index stays as the last guard for two simultaneous requests.
        var name = request.Name.Trim();
        var normalized = name.ToLower();

        var nameExists = await ctx.Tags.AnyAsync(x => x.Name.ToLower() == normalized, ct);

        if (nameExists)
            throw new MarketConflictException($"Tag \"{name}\" već postoji.");

        var tag = new TagEntity
        {
            Name = name,
        };

        ctx.Tags.Add(tag);
        await ctx.SaveChangesAsync(ct);

        return tag.Id;
    }
}
