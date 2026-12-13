namespace Market.Application.Modules.Catalog.Discounts.Commands.Update;

public sealed class UpdateDiscountCommandHandler(IAppDbContext ctx) : IRequestHandler<UpdateDiscountCommand, Unit>
{
    public async Task<Unit> Handle(UpdateDiscountCommand request, CancellationToken ct)
    {
        var discount = await ctx.Discounts.FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if (discount is null)
            throw new MarketNotFoundException($"Popust {request.Id} nije pronađen.");

        // Rule 1: the product, when chosen, must exist → 404.
        if (request.ProductId is not null)
        {
            var productExists = await ctx.Products.AnyAsync(x => x.Id == request.ProductId, ct);

            if (!productExists)
                throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");
        }

        // Rule 2: the category, when chosen, must exist → 404.
        if (request.CategoryId is not null)
        {
            var categoryExists = await ctx.ProductCategories.AnyAsync(x => x.Id == request.CategoryId, ct);

            if (!categoryExists)
                throw new MarketNotFoundException($"Kategorija (ID={request.CategoryId}) nije pronađena.");
        }

        discount.Name = request.Name.Trim();
        discount.Percent = request.Percent;
        discount.ProductId = request.ProductId;
        discount.CategoryId = request.CategoryId;
        discount.StartsAtUtc = request.StartsAtUtc;
        discount.EndsAtUtc = request.EndsAtUtc;
        discount.IsActive = request.IsActive;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
