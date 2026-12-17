using Market.Application.Modules.Catalog.ProductImages.Commands.Create;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.CreateProduct;

/// <summary>
/// An employee puts a bought item up for sale as a used product, with new photos. Returns the product id.
/// The category, the brand and the condition come from the request.
/// </summary>
public sealed class CreateBuybackProductCommand : IRequest<int>
{
    /// <summary>Request size limit: all photos (2 MB each) plus 64 KB for the other fields.</summary>
    public const int MaxRequestSizeBytes =
        ProductImageEntity.Constraints.MaxImagesPerProduct * CreateProductImageCommand.MaxFileSizeBytes + 64 * 1024;

    /// <summary>Buyback request (from the route).</summary>
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Selling price.</summary>
    public decimal Price { get; set; }

    public string? Description { get; set; }
    public int WarrantyMonths { get; set; }

    /// <summary>The first photo becomes the main image.</summary>
    public List<CreateBuybackProductCommandPhoto> Photos { get; set; } = [];
}

public sealed class CreateBuybackProductCommandPhoto
{
    public byte[] Content { get; set; } = [];

    /// <summary>Content type declared by the client (e.g. "image/png"); it must match the content.</summary>
    public string ContentType { get; set; } = string.Empty;
}
