namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Create;

public sealed class CreateProductVariantCommandHandler(IAppDbContext ctx)
    : IRequestHandler<CreateProductVariantCommand, int>
{
    public async Task<int> Handle(CreateProductVariantCommand request, CancellationToken ct)
    {
        // Rule 1: the product must exist → 404.
        var productExists = await ctx.Products
            .AnyAsync(x => x.Id == request.ProductId, ct);

        if (!productExists)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        // Rule 2: a product can have at most MaxVariantsPerProduct options → 409.
        var count = await ctx.ProductVariants
            .CountAsync(x => x.ProductId == request.ProductId, ct);

        if (count >= ProductVariantEntity.Constraints.MaxVariantsPerProduct)
            throw new MarketBusinessRuleException("product.variants.limit",
                $"Proizvod može imati najviše {ProductVariantEntity.Constraints.MaxVariantsPerProduct} opcija.");

        // Rule 3: the same name only once per product, case-insensitive → 409.
        // The unique indexes stay as the last guard for two simultaneous requests.
        var name = request.Name.Trim();
        var normalizedName = name.ToLower();

        var nameExists = await ctx.ProductVariants
            .AnyAsync(x => x.ProductId == request.ProductId && x.Name.ToLower() == normalizedName, ct);

        if (nameExists)
            throw new MarketBusinessRuleException("product.variant.duplicateName",
                $"Proizvod već ima opciju \"{name}\".");

        // Rule 4: the SKU is unique among the options of all products → 409.
        var sku = request.Sku.Trim();
        var normalizedSku = sku.ToLower();

        var skuExists = await ctx.ProductVariants
            .AnyAsync(x => x.Sku.ToLower() == normalizedSku, ct);

        if (skuExists)
            throw new MarketBusinessRuleException("product.variant.duplicateSku",
                $"Opcija sa šifrom (SKU) \"{sku}\" već postoji.");

        var variant = new ProductVariantEntity
        {
            ProductId = request.ProductId,
            Name = name,
            Sku = sku,
            Price = request.Price,
            IsEnabled = request.IsEnabled
        };

        ctx.ProductVariants.Add(variant);
        await ctx.SaveChangesAsync(ct);

        return variant.Id;
    }
}
