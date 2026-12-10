namespace Market.Application.Modules.Catalog.ProductImages.Commands.SetMain;

public sealed class SetMainProductImageCommandHandler(IAppDbContext ctx)
    : IRequestHandler<SetMainProductImageCommand, Unit>
{
    public async Task<Unit> Handle(SetMainProductImageCommand request, CancellationToken ct)
    {
        // Rule: the image must belong to the product from the route,
        // otherwise /Products/1/images/50/main could change the main image of another product.
        var image = await ctx.ProductImages
            .Include(x => x.Product)
            .FirstOrDefaultAsync(x => x.Id == request.ImageId && x.ProductId == request.ProductId, ct);

        if (image is null)
            throw new MarketNotFoundException($"Slika (ID={request.ImageId}) proizvoda (ID={request.ProductId}) nije pronađena.");

        // Idempotent: the main image stays main.
        if (image.IsMain)
            return Unit.Value;

        // Rule: exactly one main image per product, so the current main image stops being main.
        var currentMainImages = await ctx.ProductImages
            .Where(x => x.ProductId == request.ProductId && x.IsMain)
            .ToListAsync(ct);

        foreach (var currentMain in currentMainImages)
            currentMain.IsMain = false;

        image.IsMain = true;

        // Product.ImageUrl is the cached copy of the main image, so it changes together with it.
        image.Product.ImageUrl = image.ImageUrl;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
