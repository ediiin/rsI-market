namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Update;

public sealed class UpdateProductSpecificationCommandHandler(IAppDbContext ctx)
    : IRequestHandler<UpdateProductSpecificationCommand, Unit>
{
    public async Task<Unit> Handle(UpdateProductSpecificationCommand request, CancellationToken ct)
    {
        // Rule 1: the specification must exist and belong to the product from the route → 404.
        var specification = await ctx.ProductSpecifications
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.ProductId == request.ProductId, ct);

        if (specification is null)
            throw new MarketNotFoundException($"Specifikacija (ID={request.Id}) proizvoda (ID={request.ProductId}) nije pronađena.");

        // Rule 2: the same name only once per product, case-insensitive → 409.
        // The specification being edited is skipped, otherwise changing only the value would be a "duplicate".
        var name = request.Name.Trim();
        var normalizedName = name.ToLower();

        var nameExists = await ctx.ProductSpecifications
            .AnyAsync(x => x.ProductId == request.ProductId
                && x.Id != request.Id
                && x.Name.ToLower() == normalizedName, ct);

        if (nameExists)
            throw new MarketBusinessRuleException("product.specification.duplicateName",
                $"Proizvod već ima specifikaciju \"{name}\".");

        specification.Name = name;
        specification.Value = request.Value.Trim();

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
