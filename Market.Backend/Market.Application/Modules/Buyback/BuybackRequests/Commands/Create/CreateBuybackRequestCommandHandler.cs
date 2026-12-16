using Market.Domain.Entities.Buyback;
using System.Globalization;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Create;

public sealed class CreateBuybackRequestCommandHandler(
    IAppDbContext ctx, IAppCurrentUser currentUser, IFileStorage fileStorage, TimeProvider timeProvider)
    : IRequestHandler<CreateBuybackRequestCommand, int>
{
    /// <summary>Sub-folder of the uploads root (served as /uploads/buyback/...).</summary>
    private const string PhotosFolder = "buyback";

    public async Task<int> Handle(CreateBuybackRequestCommand request, CancellationToken ct)
    {
        // The fields and the photos (count, size, type) are checked by CreateBuybackRequestCommandValidator.
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var category = await ctx.ProductCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ProductCategoryId, ct)
            ?? throw new MarketNotFoundException($"Kategorija (ID={request.ProductCategoryId}) nije pronađena.");

        if (!category.IsEnabled)
            throw new MarketBusinessRuleException("buyback.category.disabled",
                $"Kategorija {category.Name} je onemogućena i ne prima zahtjeve za otkup.");

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var buybackRequest = new BuybackRequestEntity
        {
            ReferenceNumber = GenerateReferenceNumber(nowUtc),
            MarketUserId = userId,
            ProductCategoryId = category.Id,
            DeviceName = request.DeviceName.Trim(),
            Brand = request.Brand.TrimToNull(),
            Description = request.Description.Trim(),
            CustomerConditionGrade = request.CustomerConditionGrade,
            ExpectedPrice = request.ExpectedPrice,
            Status = BuybackStatus.Submitted
        };
        ctx.BuybackRequests.Add(buybackRequest);

        // The first row of the status history.
        ctx.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity
        {
            BuybackRequest = buybackRequest,
            Status = BuybackStatus.Submitted,
            ChangedAtUtc = nowUtc,
            ChangedByUserId = userId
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
                var imageUrl = await fileStorage.SaveAsync(content, PhotosFolder, extension, ct);
                savedUrls.Add(imageUrl);

                ctx.BuybackPhotos.Add(new BuybackPhotoEntity { BuybackRequest = buybackRequest, ImageUrl = imageUrl });
            }

            await ctx.SaveChangesAsync(ct);
        }
        catch
        {
            // The request was not saved, so nothing would point to these files.
            foreach (var url in savedUrls)
                await fileStorage.DeleteAsync(url, CancellationToken.None);

            throw;
        }

        return buybackRequest.Id;
    }

    /// <summary>
    /// Human-readable reference number, e.g. <c>BUY-20261216-1A2B3C4D</c> (date + 8 random hex characters).
    /// </summary>
    private static string GenerateReferenceNumber(DateTime nowUtc)
    {
        var random = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return string.Create(CultureInfo.InvariantCulture, $"BUY-{nowUtc:yyyyMMdd}-{random}");
    }
}
