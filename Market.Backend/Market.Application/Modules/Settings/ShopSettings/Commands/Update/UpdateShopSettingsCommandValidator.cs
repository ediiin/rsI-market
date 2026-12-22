using Market.Domain.Entities.Settings;

namespace Market.Application.Modules.Settings.ShopSettings.Commands.Update;

public sealed class UpdateShopSettingsCommandValidator : AbstractValidator<UpdateShopSettingsCommand>
{
    public UpdateShopSettingsCommandValidator()
    {
        // The column has 2 decimals: without the last rule 9.999 would be saved as 10.00.
        RuleFor(x => x.CourierPrice)
            .NotNull().WithMessage("Cijena dostave je obavezna.")
            .InclusiveBetween(0m, ShopSettingsEntity.Constraints.CourierPriceMax)
                .WithMessage($"Cijena dostave mora biti od 0 do {ShopSettingsEntity.Constraints.CourierPriceMax} KM.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Cijena dostave može imati najviše 2 decimale.");

        RuleFor(x => x.LowStockThreshold)
            .NotNull().WithMessage("Prag niske zalihe je obavezan.")
            .InclusiveBetween(0, ShopSettingsEntity.Constraints.LowStockThresholdMax)
                .WithMessage($"Prag niske zalihe mora biti od 0 do {ShopSettingsEntity.Constraints.LowStockThresholdMax}.");
    }
}
