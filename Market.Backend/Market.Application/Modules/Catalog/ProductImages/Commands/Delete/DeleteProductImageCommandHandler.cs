namespace Market.Application.Modules.Catalog.ProductImages.Commands.Delete;

public sealed class DeleteProductImageCommandHandler(IAppDbContext ctx, IFileStorage fileStorage)
    : IRequestHandler<DeleteProductImageCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductImageCommand request, CancellationToken ct)
    {
        // Rule: the image must belong to the product from the route (same as SetMain).
        var image = await ctx.ProductImages
            .Include(x => x.Product)
            .FirstOrDefaultAsync(x => x.Id == request.ImageId && x.ProductId == request.ProductId, ct);

        if (image is null)
            throw new MarketNotFoundException($"Slika (ID={request.ImageId}) proizvoda (ID={request.ProductId}) " +
                $"nije pronađena.");

        ctx.ProductImages.Remove(image);

        // Rule: when the main image is deleted, the oldest remaining image becomes main,
        // so the product never has images without a main one. Without remaining images the product has no image.
        if (image.IsMain)
        {
            var nextMain = await ctx.ProductImages
                .Where(x => x.ProductId == request.ProductId && x.Id != image.Id)
                .OrderBy(x => x.Id)
                .FirstOrDefaultAsync(ct);

            if (nextMain is not null)
                nextMain.IsMain = true;

            // Product.ImageUrl is the cached copy of the main image.
            image.Product.ImageUrl = nextMain?.ImageUrl;
        }

        await ctx.SaveChangesAsync(ct);

        // The file is deleted only after the database no longer points to it.
        await fileStorage.DeleteAsync(image.ImageUrl, ct);

        return Unit.Value;
    }
}
