using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.CreateProduct;

public sealed class CreateBuybackProductCommandHandler(
    IAppDbContext ctx, IAppCurrentUser currentUser, IFileStorage fileStorage, TimeProvider timeProvider)
    : IRequestHandler<CreateBuybackProductCommand, int>
{
    /// <summary>Sub-folder of the uploads root, the same one as for all product images.</summary>
    private const string ProductImagesFolder = "products";

    public async Task<int> Handle(CreateBuybackProductCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može objaviti otkupljeni uređaj.");

        var buybackRequest = await ctx.BuybackRequests
            .Include(x => x.ProductCategory)
            .Include(x => x.Appraisal)
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new MarketNotFoundException($"Zahtjev za otkup (ID={request.Id}) nije pronađen.");

        // Rule 1: only an item the shop has already bought, and only once (a listed request is not Completed any more).
        if (buybackRequest.Status != BuybackStatus.Completed || buybackRequest.Appraisal is null)
            throw new MarketBusinessRuleException("buyback.product.notCompleted",
                $"Uređaj iz zahtjeva {buybackRequest.ReferenceNumber} nije otkupljen ili je već objavljen.");

        // Rule 2: the same as for every other product.
        if (!buybackRequest.ProductCategory.IsEnabled)
            throw new MarketBusinessRuleException("product.category.disabled",
                $"Kategorija {buybackRequest.ProductCategory.Name} je onemogućena i ne može se dodijeliti proizvodu.");

        // The name is not checked: only new products need a unique one. The SKU is the number of the request.
        var product = new ProductEntity
        {
            Name = request.Name.Trim(),
            Description = request.Description.TrimToNull(),
            Price = request.Price,
            StockQuantity = 1,
            CategoryId = buybackRequest.ProductCategoryId,
            IsEnabled = true,
            Brand = buybackRequest.Brand,
            Sku = buybackRequest.ReferenceNumber,
            Condition = ProductCondition.Used,
            ConditionGrade = buybackRequest.Appraisal.ConditionGrade,
            WarrantyMonths = request.WarrantyMonths,
            SourceBuybackRequestId = buybackRequest.Id
        };
        ctx.Products.Add(product);

        // Every change of stock has a movement.
        ctx.StockMovements.Add(new StockMovementEntity
        {
            Product = product,
            Type = StockMovementType.Buyback,
            Quantity = 1,
            StockAfter = 1,
            CreatedByUserId = currentUser.UserId
        });

        buybackRequest.Status = BuybackStatus.Listed;

        ctx.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity
        {
            BuybackRequestId = buybackRequest.Id,
            Status = BuybackStatus.Listed,
            ChangedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            ChangedByUserId = currentUser.UserId
        });

        // Files are not part of the database transaction, so we remember what was saved on the disk.
        var savedUrls = new List<string>();

        try
        {
            foreach (var photo in request.Photos)
            {
                // The extension comes from the detected type, never from the client's file name.
                var extension = ImageFileSignature.GetFileExtension(ImageFileSignature.DetectContentType(photo.Content)!);

                using var content = new MemoryStream(photo.Content);
                var imageUrl = await fileStorage.SaveAsync(content, ProductImagesFolder, extension, ct);
                savedUrls.Add(imageUrl);

                // The first photo is the main image.
                ctx.ProductImages.Add(new ProductImageEntity { Product = product, ImageUrl = imageUrl, IsMain = savedUrls.Count == 1 });
            }

            // Product.ImageUrl is the cached copy of the main image.
            product.ImageUrl = savedUrls[0];

            // Status is a concurrency token: if another employee was faster, this save fails (409).
            await ctx.SaveChangesAsync(ct);
        }
        catch
        {
            // The product was not saved, so nothing would point to these files.
            foreach (var url in savedUrls)
                await fileStorage.DeleteAsync(url, CancellationToken.None);

            throw;
        }

        return product.Id;
    }
}
