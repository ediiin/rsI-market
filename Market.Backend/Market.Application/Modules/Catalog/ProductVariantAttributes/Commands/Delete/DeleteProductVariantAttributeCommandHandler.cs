namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Delete;

public sealed class DeleteProductVariantAttributeCommandHandler(IAppDbContext ctx)
    : IRequestHandler<DeleteProductVariantAttributeCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductVariantAttributeCommand request, CancellationToken ct)
    {
        // Rule: the attribute must exist and belong to the option and product from the route → 404.
        var attribute = await ctx.ProductVariantAttributes
            .FirstOrDefaultAsync(x => x.Id == request.Id
                && x.ProductVariantId == request.VariantId
                && x.ProductVariant.ProductId == request.ProductId, ct);

        if (attribute is null)
            throw new MarketNotFoundException($"Atribut (ID={request.Id}) opcije (ID={request.VariantId}) nije pronađen.");

        // Soft delete: the unique index skips deleted rows, so the same name can be added again later.
        ctx.ProductVariantAttributes.Remove(attribute);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
