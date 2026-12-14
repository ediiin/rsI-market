namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Create;

public sealed class CreateProductVariantAttributeCommandHandler(IAppDbContext ctx)
    : IRequestHandler<CreateProductVariantAttributeCommand, int>
{
    public async Task<int> Handle(CreateProductVariantAttributeCommand request, CancellationToken ct)
    {
        // Rule 1: the option must exist and belong to the product from the route → 404.
        var variantExists = await ctx.ProductVariants
            .AnyAsync(x => x.Id == request.VariantId && x.ProductId == request.ProductId, ct);

        if (!variantExists)
            throw new MarketNotFoundException($"Opcija (ID={request.VariantId}) proizvoda (ID={request.ProductId}) nije pronađena.");

        // Rule 2: an option can have at most MaxAttributesPerVariant attributes → 409.
        var count = await ctx.ProductVariantAttributes
            .CountAsync(x => x.ProductVariantId == request.VariantId, ct);

        if (count >= ProductVariantAttributeEntity.Constraints.MaxAttributesPerVariant)
            throw new MarketBusinessRuleException("product.variant.attributes.limit",
                $"Opcija može imati najviše {ProductVariantAttributeEntity.Constraints.MaxAttributesPerVariant} atributa.");

        // Rule 3: one variant cannot have two values for the same attribute (e.g. Boja = Crna and Boja = Bijela) → 409.
        // The unique index stays as the last guard for two simultaneous requests.
        var name = request.Name.Trim();
        var normalizedName = name.ToLower();

        var nameExists = await ctx.ProductVariantAttributes
            .AnyAsync(x => x.ProductVariantId == request.VariantId && x.Name.ToLower() == normalizedName, ct);

        if (nameExists)
            throw new MarketBusinessRuleException("product.variant.attribute.duplicateName",
                $"Opcija već ima atribut \"{name}\".");

        var attribute = new ProductVariantAttributeEntity
        {
            ProductVariantId = request.VariantId,
            Name = name,
            Value = request.Value.Trim()
        };

        ctx.ProductVariantAttributes.Add(attribute);
        await ctx.SaveChangesAsync(ct);

        return attribute.Id;
    }
}
