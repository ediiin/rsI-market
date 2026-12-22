namespace Market.Application.Modules.Catalog.ProductVariants.Commands.Update;

public sealed class UpdateProductVariantCommandValidator : AbstractValidator<UpdateProductVariantCommand>
{
    public UpdateProductVariantCommandValidator()
    {
        // Only the request itself is checked here (no database access).
        // Missing option and duplicates need the database, so the handler checks them.
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.ProductId).GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv opcije je obavezan.")
            .MaximumLength(ProductVariantEntity.Constraints.NameMaxLength)
                .WithMessage($"Naziv opcije može imati najviše {ProductVariantEntity.Constraints.NameMaxLength} znakova.");

        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("Šifra (SKU) je obavezna.")
            .MaximumLength(ProductVariantEntity.Constraints.SkuMaxLength)
                .WithMessage($"Šifra (SKU) može imati najviše {ProductVariantEntity.Constraints.SkuMaxLength} znakova.");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0).WithMessage("Cijena ne može biti negativna.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Cijena može imati najviše 2 decimale i 16 cifara prije zareza.");
    }
}
