namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;

public sealed class DeleteProductVariantCommandHandler(IAppDbContext ctx)
    : IRequestHandler<DeleteProductVariantCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductVariantCommand request, CancellationToken ct)
    {
        // Rule: the option must exist and belong to the product from the route → 404.
        var variant = await ctx.ProductVariants
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.ProductId == request.ProductId, ct);

        if (variant is null)
            throw new MarketNotFoundException($"Opcija (ID={request.Id}) proizvoda (ID={request.ProductId}) nije pronađena.");

        // Soft delete: the unique indexes skip deleted rows, so the same name and SKU can be used again later.
        ctx.ProductVariants.Remove(variant);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
