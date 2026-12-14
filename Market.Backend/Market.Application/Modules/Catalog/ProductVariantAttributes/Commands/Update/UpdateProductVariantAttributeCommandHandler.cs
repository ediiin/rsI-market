namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Update;

public sealed class UpdateProductVariantAttributeCommandHandler(IAppDbContext ctx)
    : IRequestHandler<UpdateProductVariantAttributeCommand, Unit>
{
    public async Task<Unit> Handle(UpdateProductVariantAttributeCommand request, CancellationToken ct)
    {
        // Rule 1: the attribute must exist and belong to the option and product from the route → 404.
        var attribute = await ctx.ProductVariantAttributes
            .FirstOrDefaultAsync(x => x.Id == request.Id
                && x.ProductVariantId == request.VariantId
                && x.ProductVariant.ProductId == request.ProductId, ct);

        if (attribute is null)
            throw new MarketNotFoundException($"Atribut (ID={request.Id}) opcije (ID={request.VariantId}) nije pronađen.");

        // Rule 2: the same name only once per option, case-insensitive → 409.
        // The attribute being edited is skipped, otherwise changing only the value would be a "duplicate".
        var name = request.Name.Trim();
        var normalizedName = name.ToLower();

        var nameExists = await ctx.ProductVariantAttributes
            .AnyAsync(x => x.ProductVariantId == request.VariantId
                && x.Id != request.Id
                && x.Name.ToLower() == normalizedName, ct);

        if (nameExists)
            throw new MarketBusinessRuleException("product.variant.attribute.duplicateName",
                $"Opcija već ima atribut \"{name}\".");

        attribute.Name = name;
        attribute.Value = request.Value.Trim();

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
