using Market.Domain.Common;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Buyback;

/// <summary>
/// Request of a customer to sell a used item to the shop.
/// </summary>
public class BuybackRequestEntity : BaseEntity
{
    /// <summary>
    /// Human-readable number, e.g. BUY-20261216-1A2B3C4D.
    /// </summary>
    public string ReferenceNumber { get; set; } = string.Empty;

    /// <summary>
    /// Customer who sells the item.
    /// </summary>
    public int MarketUserId { get; set; }
    public MarketUserEntity MarketUser { get; set; } = null!;

    /// <summary>
    /// Category the item belongs to.
    /// </summary>
    public int ProductCategoryId { get; set; }
    public ProductCategoryEntity ProductCategory { get; set; } = null!;

    /// <summary>
    /// Name of the item, e.g. "PlayStation 5 Slim".
    /// </summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>
    /// Brand, e.g. "Sony". (optional)
    /// </summary>
    public string? Brand { get; set; }

    /// <summary>
    /// Condition, damage and accessories, described by the customer.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Condition in the customer's opinion, 1 (poor) to 5 (like new).
    /// </summary>
    public int CustomerConditionGrade { get; set; }

    /// <summary>
    /// Price the customer would like to get. (optional)
    /// </summary>
    public decimal? ExpectedPrice { get; set; }

    /// <summary>
    /// Approximate price from the photos, set by the employee on PreApproved. (optional)
    /// The final price is <see cref="BuybackAppraisalEntity.FinalPrice"/>.
    /// </summary>
    public decimal? EstimatedPrice { get; set; }

    /// <summary>
    /// Current status. All earlier statuses are in <see cref="StatusHistory"/>.
    /// </summary>
    public BuybackStatus Status { get; set; }

    public IReadOnlyCollection<BuybackPhotoEntity> Photos { get; private set; } = new List<BuybackPhotoEntity>();

    public IReadOnlyCollection<BuybackStatusHistoryEntity> StatusHistory { get; private set; } = new List<BuybackStatusHistoryEntity>();

    /// <summary>
    /// When the customer brings the item. (null until it is scheduled)
    /// </summary>
    public AppointmentEntity? Appointment { get; set; }

    /// <summary>
    /// Check in the store and the agreed price. (null until the request is completed)
    /// </summary>
    public BuybackAppraisalEntity? Appraisal { get; set; }

    /// <summary>
    /// Used product in the catalog. (null until the item is listed)
    /// </summary>
    public ProductEntity? Product { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int ReferenceNumberMaxLength = 30;

        public const int DeviceNameMaxLength = 150;

        public const int BrandMaxLength = 100;

        public const int DescriptionMaxLength = 2000;

        public const int ConditionGradeMin = 1;

        public const int ConditionGradeMax = 5;
    }
}
