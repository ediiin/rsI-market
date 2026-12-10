namespace Market.Application.Modules.Catalog.ProductImages.Commands.Create;

public sealed class CreateProductImageCommandHandler(IAppDbContext ctx, IFileStorage fileStorage)
    : IRequestHandler<CreateProductImageCommand, CreateProductImageCommandDto>
{
    /// <summary>
    /// Sub-folder of the uploads root for product images (served as /uploads/products/...).
    /// </summary>
    private const string ProductImagesFolder = "products";

    public async Task<CreateProductImageCommandDto> Handle(CreateProductImageCommand request, CancellationToken ct)
    {
        // Size, type and file signature are checked by CreateProductImageCommandValidator.
        // Rules that need the database are checked here: missing product → 404, too many images → 409.
        var product = await ctx.Products
            .FirstOrDefaultAsync(x => x.Id == request.ProductId, ct);

        if (product is null)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        // Rule: a product can have at most MaxImagesPerProduct images (gallery stays small and fast to load).
        var imageCount = await ctx.ProductImages
            .CountAsync(x => x.ProductId == product.Id, ct);

        if (imageCount >= ProductImageEntity.Constraints.MaxImagesPerProduct)
            throw new MarketBusinessRuleException("product.images.limit",
                $"Proizvod može imati najviše {ProductImageEntity.Constraints.MaxImagesPerProduct} slika. " +
                $"Prvo obrišite neku sliku.");

        // The extension comes from the detected signature, never from the client's file name.
        var contentType = ImageFileSignature.DetectContentType(request.Content)!;
        var extension = ImageFileSignature.GetFileExtension(contentType);

        string imageUrl;
        await using (var content = new MemoryStream(request.Content, writable: false))
        {
            imageUrl = await fileStorage.SaveAsync(content, ProductImagesFolder, extension, ct);
        }

        // Rule: the first image of a product automatically becomes the main image,
        // so a product with images always has exactly one main image.
        var isMain = imageCount == 0;

        var image = new ProductImageEntity
        {
            ProductId = product.Id,
            ImageUrl = imageUrl,
            IsMain = isMain
        };

        ctx.ProductImages.Add(image);

        // Product.ImageUrl is the cached copy of the main image (used by lists, catalog and cart).
        if (isMain)
            product.ImageUrl = imageUrl;

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch
        {
            // The database does not point to the new file, so it would be orphaned.
            await fileStorage.DeleteAsync(imageUrl, CancellationToken.None);
            throw;
        }

        return new CreateProductImageCommandDto { Id = image.Id, ImageUrl = imageUrl, IsMain = isMain };
    }
}
