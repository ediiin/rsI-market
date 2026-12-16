using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Create;

/// <summary>
/// Sends a buyback request with photos. The controller copies every uploaded file into plain bytes,
/// because the Application layer must not depend on ASP.NET Core types (<c>IFormFile</c>).
/// </summary>
public sealed class CreateBuybackRequestCommand : IRequest<int>
{
    /// <summary>Largest accepted photo: 2 MB.</summary>
    public const int MaxPhotoSizeBytes = 2 * 1024 * 1024;

    /// <summary>Request size limit: all photos plus 64 KB for the other fields.</summary>
    public const int MaxRequestSizeBytes = BuybackPhotoEntity.Constraints.MaxPhotosPerRequest * MaxPhotoSizeBytes + 64 * 1024;

    public int ProductCategoryId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string? Brand { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>Condition in the customer's opinion, 1 (poor) to 5 (like new).</summary>
    public int CustomerConditionGrade { get; set; }

    public decimal? ExpectedPrice { get; set; }

    public List<CreateBuybackRequestCommandPhoto> Photos { get; set; } = [];
}

public sealed class CreateBuybackRequestCommandPhoto
{
    public byte[] Content { get; set; } = [];

    /// <summary>Content type declared by the client (e.g. "image/png"); it must match the content.</summary>
    public string ContentType { get; set; } = string.Empty;
}
