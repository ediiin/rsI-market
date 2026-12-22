namespace Market.Application.Modules.Settings.ShopSettings.Queries.Get;

public sealed class GetShopSettingsQueryDto
{
    /// <summary>Price of courier delivery in KM, 0 means free.</summary>
    public required decimal CourierPrice { get; init; }

    /// <summary>A new product with this many pieces or fewer is low on stock.</summary>
    public required int LowStockThreshold { get; init; }
}
