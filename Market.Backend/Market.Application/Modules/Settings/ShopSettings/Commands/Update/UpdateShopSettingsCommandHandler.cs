namespace Market.Application.Modules.Settings.ShopSettings.Commands.Update;

public sealed class UpdateShopSettingsCommandHandler(IAppDbContext ctx)
    : IRequestHandler<UpdateShopSettingsCommand, Unit>
{
    public async Task<Unit> Handle(UpdateShopSettingsCommand request, CancellationToken ct)
    {
        // The only row of the table.
        var settings = await ctx.ShopSettings.SingleAsync(ct);

        // The validator guarantees that both values are sent.
        settings.CourierPrice = request.CourierPrice!.Value;
        settings.LowStockThreshold = request.LowStockThreshold!.Value;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
