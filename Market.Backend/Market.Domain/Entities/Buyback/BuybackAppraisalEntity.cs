using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Buyback;

/// <summary>
/// Final check of the item in the store with the price offered to the customer. One per request.
/// </summary>
public class BuybackAppraisalEntity : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequestEntity BuybackRequest { get; set; } = null!;

    /// <summary>
    /// Employee who checked the item.
    /// </summary>
    public int AppraisedByUserId { get; set; }
    public MarketUserEntity AppraisedByUser { get; set; } = null!;

    /// <summary>
    /// Real condition, 1 (poor) to 5 (like new). Same scale as <see cref="Catalog.ProductEntity.ConditionGrade"/>.
    /// </summary>
    public int ConditionGrade { get; set; }

    /// <summary>
    /// Price the shop offers for the item.
    /// </summary>
    public decimal OfferedPrice { get; set; }

    /// <summary>
    /// What was found at the check. (optional)
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// The customer can accept the offer until this moment (UTC).
    /// </summary>
    public DateTime ValidUntilUtc { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int NoteMaxLength = 1000;
    }
}
