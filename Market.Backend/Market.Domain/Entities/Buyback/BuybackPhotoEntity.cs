using Market.Domain.Common;

namespace Market.Domain.Entities.Buyback;

/// <summary>
/// One photo of the item in a buyback request.
/// </summary>
public class BuybackPhotoEntity : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequestEntity BuybackRequest { get; set; } = null!;

    /// <summary>
    /// Relative URL of the stored file, e.g. <c>/uploads/buyback/{guid}.webp</c>.
    /// </summary>
    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int ImageUrlMaxLength = 500;

        public const int MinPhotosPerRequest = 4;

        public const int MaxPhotosPerRequest = 8;
    }
}
