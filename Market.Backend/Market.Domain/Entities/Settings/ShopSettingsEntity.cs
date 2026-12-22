using Market.Domain.Common;

namespace Market.Domain.Entities.Settings;

/// <summary>
/// Values the administrator can change without a code change.
/// The table always has exactly one row: it comes with the migration and is only edited, never added or deleted.
/// </summary>
public class ShopSettingsEntity : BaseEntity
{
    /// <summary>
    /// Price of courier delivery in KM, 0 means free. Copied to the order, so a change does not touch existing orders.
    /// </summary>
    public decimal CourierPrice { get; set; }

    /// <summary>
    /// A new product with this many pieces or fewer is low on stock.
    /// </summary>
    public int LowStockThreshold { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const decimal CourierPriceMax = 100m;

        public const int LowStockThresholdMax = 1000;
    }
}
