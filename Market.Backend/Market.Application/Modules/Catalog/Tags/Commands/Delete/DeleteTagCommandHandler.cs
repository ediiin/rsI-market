namespace Market.Application.Modules.Catalog.Tags.Commands.Delete;

public sealed class DeleteTagCommandHandler(IAppDbContext ctx)
    : IRequestHandler<DeleteTagCommand, Unit>
{
    public async Task<Unit> Handle(DeleteTagCommand request, CancellationToken ct)
    {
        // Rule: the tag must exist → 404.
        var tag = await ctx.Tags
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if (tag is null)
            throw new MarketNotFoundException($"Tag (ID={request.Id}) nije pronađen.");

        // A product can exist without a tag, so the tag may be deleted even when it is in use.
        // Its links are deleted too, otherwise they would point to a deleted tag.
        var productTags = await ctx.ProductTags
            .Where(x => x.TagId == tag.Id)
            .ToListAsync(ct);

        ctx.ProductTags.RemoveRange(productTags);
        ctx.Tags.Remove(tag);

        // One SaveChanges = one transaction: the tag and its links are deleted together or not at all.
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
