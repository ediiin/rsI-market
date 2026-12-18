using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.B2B;

/// <summary>
/// Request of a company for a larger quantity. When an employee makes an offer, the same record becomes the quote (predračun).
/// </summary>
public class B2BQuoteEntity : BaseEntity
{
    /// <summary>
    /// Human-readable number, e.g. B2B-20261217-1A2B3C4D.
    /// </summary>
    public string ReferenceNumber { get; set; } = string.Empty;

    /// <summary>
    /// User who sent the request in the name of the company.
    /// </summary>
    public int MarketUserId { get; set; }
    public MarketUserEntity MarketUser { get; set; } = null!;

    public string CompanyName { get; set; } = string.Empty;

    /// <summary>
    /// Identification number of the company (JIB), always 13 digits.
    /// </summary>
    public string CompanyIdNumber { get; set; } = string.Empty;

    /// <summary>
    /// Person the shop can contact about this quote.
    /// </summary>
    public string ContactName { get; set; } = string.Empty;

    public string ContactPhone { get; set; } = string.Empty;

    /// <summary>
    /// Message of the company. (optional)
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// Current status. All earlier statuses are in <see cref="StatusHistory"/>.
    /// </summary>
    public B2BQuoteStatus Status { get; set; }

    /// <summary>
    /// Total of all items after the discounts, without delivery. Before the offer it is calculated from the requested quantities.
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Until when the offer can be accepted (UTC). (null until an offer is made)
    /// </summary>
    public DateTime? ValidUntilUtc { get; set; }

    public IReadOnlyCollection<B2BQuoteItemEntity> Items { get; private set; } = new List<B2BQuoteItemEntity>();

    public IReadOnlyCollection<B2BQuoteStatusHistoryEntity> StatusHistory { get; private set; } = new List<B2BQuoteStatusHistoryEntity>();

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int ReferenceNumberMaxLength = 30;

        public const int CompanyNameMaxLength = 150;

        public const int CompanyIdNumberLength = 13;

        public const int ContactNameMaxLength = 100;

        public const int ContactPhoneMaxLength = 30;

        public const int NoteMaxLength = 1000;

        public const int MaxItems = 50;

        public const int MaxQuantityPerItem = 1000;

        /// <summary>
        /// Smallest total of regular prices for a request, the same as the first discount step.
        /// </summary>
        public const decimal MinimumAmount = 500m;

        // Discount steps by the total of regular prices. Later they move to the shop settings.
        public const decimal SmallDiscountFromAmount = 500m;
        public const decimal SmallDiscountPercent = 0.05m;
        public const decimal BigDiscountFromAmount = 2000m;
        public const decimal BigDiscountPercent = 0.10m;

        /// <summary>
        /// The biggest discount an employee can give on an item in the offer (0.30 = 30 %).
        /// </summary>
        public const decimal MaxOfferDiscountPercent = 0.30m;

        /// <summary>
        /// The longest time an offer can be valid, in days.
        /// </summary>
        public const int MaxOfferValidDays = 30;
    }
}
