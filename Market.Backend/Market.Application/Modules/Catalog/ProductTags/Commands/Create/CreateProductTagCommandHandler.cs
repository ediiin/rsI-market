namespace Market.Application.Modules.Catalog.ProductTags.Commands.Create;

public sealed class CreateProductTagCommandHandler(IAppDbContext ctx)
    : IRequestHandler<CreateProductTagCommand, Unit>
{
    public async Task<Unit> Handle(CreateProductTagCommand request, CancellationToken ct)
    {
        // Rule 1: the product must exist → 404.
        var productExists = await ctx.Products
            .AnyAsync(x => x.Id == request.ProductId, ct);

        if (!productExists)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        // Rule 2: the tag must exist → 404.
        var tagExists = await ctx.Tags
            .AnyAsync(x => x.Id == request.TagId, ct);

        if (!tagExists)
            throw new MarketNotFoundException($"Tag (ID={request.TagId}) nije pronađen.");

        // Rule 3: a product can have the same tag only once → 409.
        // The unique index stays as the last guard for two simultaneous requests.
        var alreadyAdded = await ctx.ProductTags
            .AnyAsync(x => x.ProductId == request.ProductId && x.TagId == request.TagId, ct);

        if (alreadyAdded)
            throw new MarketBusinessRuleException("product.tag.duplicate",
                "Proizvod već ima ovaj tag.");

        // Rule 4: a product can have at most MaxTagsPerProduct tags → 409.
        var count = await ctx.ProductTags
            .CountAsync(x => x.ProductId == request.ProductId, ct);

        if (count >= ProductTagEntity.Constraints.MaxTagsPerProduct)
            throw new MarketBusinessRuleException("product.tags.limit",
                $"Proizvod može imati najviše {ProductTagEntity.Constraints.MaxTagsPerProduct} tagova.");

        ctx.ProductTags.Add(new ProductTagEntity
        {
            ProductId = request.ProductId,
            TagId = request.TagId
        });

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
