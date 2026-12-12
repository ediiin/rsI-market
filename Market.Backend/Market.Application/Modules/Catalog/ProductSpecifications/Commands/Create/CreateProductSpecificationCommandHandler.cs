namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Create;

public sealed class CreateProductSpecificationCommandHandler(IAppDbContext ctx)
    : IRequestHandler<CreateProductSpecificationCommand, int>
{
    public async Task<int> Handle(CreateProductSpecificationCommand request, CancellationToken ct)
    {
        // Rule 1: the product must exist → 404.
        var productExists = await ctx.Products
            .AnyAsync(x => x.Id == request.ProductId, ct);

        if (!productExists)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        // Rule 2: a product can have at most MaxSpecificationsPerProduct specifications → 409.
        var count = await ctx.ProductSpecifications
            .CountAsync(x => x.ProductId == request.ProductId, ct);

        if (count >= ProductSpecificationEntity.Constraints.MaxSpecificationsPerProduct)
            throw new MarketBusinessRuleException("product.specifications.limit",
                $"Proizvod može imati najviše {ProductSpecificationEntity.Constraints.MaxSpecificationsPerProduct} specifikacija.");

        // Rule 3: the same name only once per product, case-insensitive → 409.
        // The unique index stays as the last guard for two simultaneous requests.
        var name = request.Name.Trim();
        var normalizedName = name.ToLower();

        var nameExists = await ctx.ProductSpecifications
            .AnyAsync(x => x.ProductId == request.ProductId && x.Name.ToLower() == normalizedName, ct);

        if (nameExists)
            throw new MarketBusinessRuleException("product.specification.duplicateName",
                $"Proizvod već ima specifikaciju \"{name}\".");

        var specification = new ProductSpecificationEntity
        {
            ProductId = request.ProductId,
            Name = name,
            Value = request.Value.Trim()
        };

        ctx.ProductSpecifications.Add(specification);
        await ctx.SaveChangesAsync(ct);

        return specification.Id;
    }
}
