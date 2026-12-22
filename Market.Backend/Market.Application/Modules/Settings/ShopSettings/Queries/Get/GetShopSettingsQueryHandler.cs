namespace Market.Application.Modules.Settings.ShopSettings.Queries.Get;

public sealed class GetShopSettingsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<GetShopSettingsQuery, GetShopSettingsQueryDto>
{
    public async Task<GetShopSettingsQueryDto> Handle(GetShopSettingsQuery request, CancellationToken ct)
    {
        // There is always exactly one row (it comes with the migration), so there is no "not found" case.
        return await ctx.ShopSettings
            .AsNoTracking()
            .Select(x => new GetShopSettingsQueryDto
            {
                CourierPrice = x.CourierPrice,
                LowStockThreshold = x.LowStockThreshold
            })
            .SingleAsync(ct);
    }
}
