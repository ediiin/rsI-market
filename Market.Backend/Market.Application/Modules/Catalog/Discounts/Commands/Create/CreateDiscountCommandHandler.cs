namespace Market.Application.Modules.Catalog.Discounts.Commands.Create;

public sealed class CreateDiscountCommandHandler(IAppDbContext ctx) : IRequestHandler<CreateDiscountCommand, int>
{
    public async Task<int> Handle(CreateDiscountCommand request, CancellationToken ct)
    {
        // Rule 1: the product, when chosen, must exist → 404.
        if(request.ProductId is not null)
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

        // Overlapping discounts are allowed: when more of them apply, the biggest one wins.
        var discount = new DiscountEntity
        {
            Name = request.Name.Trim(),
            Percent = request.Percent,
            ProductId = request.ProductId,
            CategoryId = request.CategoryId,
            StartsAtUtc = request.StartsAtUtc,
            EndsAtUtc = request.EndsAtUtc,
            IsActive = request.IsActive
        };

        ctx.Discounts.Add(discount);
        await ctx.SaveChangesAsync(ct);

        return discount.Id;
    }
}
