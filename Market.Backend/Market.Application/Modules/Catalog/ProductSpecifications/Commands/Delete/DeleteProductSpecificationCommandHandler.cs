namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Delete;

public sealed class DeleteProductSpecificationCommandHandler(IAppDbContext ctx)
    : IRequestHandler<DeleteProductSpecificationCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductSpecificationCommand request, CancellationToken ct)
    {
        // Rule: the specification must exist and belong to the product from the route → 404.
        var specification = await ctx.ProductSpecifications
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.ProductId == request.ProductId, ct);

        if (specification is null)
            throw new MarketNotFoundException($"Specifikacija (ID={request.Id}) proizvoda (ID={request.ProductId}) nije pronađena.");

        // Soft delete: DatabaseContext sets IsDeleted = true. The unique index skips deleted rows,
        // so the same name can be added again later.
        ctx.ProductSpecifications.Remove(specification);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
