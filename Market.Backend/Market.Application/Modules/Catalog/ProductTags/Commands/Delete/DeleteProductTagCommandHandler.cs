namespace Market.Application.Modules.Catalog.ProductTags.Commands.Delete;

public sealed class DeleteProductTagCommandHandler(IAppDbContext ctx)
    : IRequestHandler<DeleteProductTagCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductTagCommand request, CancellationToken ct)
    {
        // Rule: the product must have this tag → 404.
        var productTag = await ctx.ProductTags
            .FirstOrDefaultAsync(x => x.ProductId == request.ProductId && x.TagId == request.TagId, ct);

        if (productTag is null)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nema tag (ID={request.TagId}).");

        // Only the link is deleted, not the tag. The unique index skips deleted rows,
        // so the same tag can be added to the product again.
        ctx.ProductTags.Remove(productTag);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
