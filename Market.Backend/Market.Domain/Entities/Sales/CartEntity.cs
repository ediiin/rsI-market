using Market.Domain.Common;
using Market.Domain.Entities.Identity;

namespace Market.Domain.Entities.Sales;

/// <summary>
/// Cart of a logged-in user. Every user has at most one; it is created with the first added product.
/// </summary>
public class CartEntity : BaseEntity
{
    public int MarketUserId { get; set; }
    public MarketUserEntity MarketUser { get; set; } = null!;

    public IReadOnlyCollection<CartItemEntity> Items { get; private set; } = new List<CartItemEntity>();

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// </summary>
    public static class Constraints
    {
        /// <summary>
        /// Different products and options in one cart, together with the ones saved for later.
        /// </summary>
        public const int MaxItems = 50;

        public const int MaxQuantityPerItem = 999;
    }
}
