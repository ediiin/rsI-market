namespace Market.Application.Modules.Settings.ShopSettings.Queries.Get;

/// <summary>
/// Current shop settings. Public, because the checkout shows the courier price before the order is made.
/// </summary>
public sealed class GetShopSettingsQuery : IRequest<GetShopSettingsQueryDto>
{
}
