namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Update;

public sealed class UpdateProductVariantCommandHandler(IAppDbContext ctx)
    : IRequestHandler<UpdateProductVariantCommand, Unit>
{
    public async Task<Unit> Handle(UpdateProductVariantCommand request, CancellationToken ct)
    {
        // Rule 1: the option must exist and belong to the product from the route → 404.
        var variant = await ctx.ProductVariants
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.ProductId == request.ProductId, ct);

        if (variant is null)
            throw new MarketNotFoundException($"Opcija (ID={request.Id}) proizvoda (ID={request.ProductId}) nije pronađena.");

        // Rule 2: the same name only once per product, case-insensitive → 409.
        // The option being edited is skipped, otherwise changing only the price would be a "duplicate".
        var name = request.Name.Trim();
        var normalizedName = name.ToLower();

        var nameExists = await ctx.ProductVariants
            .AnyAsync(x => x.ProductId == request.ProductId
                && x.Id != request.Id
                && x.Name.ToLower() == normalizedName, ct);

        if (nameExists)
            throw new MarketBusinessRuleException("product.variant.duplicateName",
                $"Proizvod već ima opciju \"{name}\".");

        // Rule 3: the SKU is unique among the options of all products → 409.
        var sku = request.Sku.Trim();
        var normalizedSku = sku.ToLower();

        var skuExists = await ctx.ProductVariants
            .AnyAsync(x => x.Id != request.Id && x.Sku.ToLower() == normalizedSku, ct);

        if (skuExists)
            throw new MarketBusinessRuleException("product.variant.duplicateSku",
                $"Opcija sa šifrom (SKU) \"{sku}\" već postoji.");

        variant.Name = name;
        variant.Sku = sku;
        variant.Price = request.Price;
        variant.IsEnabled = request.IsEnabled;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
