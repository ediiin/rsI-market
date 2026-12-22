namespace Market.Application.Modules.Settings.ShopSettings.Commands.Update;

/// <summary>
/// Changes the shop settings. Both values are always sent.
/// They are nullable, so a missing value gives an error instead of silently becoming 0 (free delivery).
/// </summary>
public sealed class UpdateShopSettingsCommand : IRequest<Unit>
{
    /// <summary>Price of courier delivery in KM, 0 means free.</summary>
    public decimal? CourierPrice { get; set; }

    /// <summary>A new product with this many pieces or fewer is low on stock.</summary>
    public int? LowStockThreshold { get; set; }
}
