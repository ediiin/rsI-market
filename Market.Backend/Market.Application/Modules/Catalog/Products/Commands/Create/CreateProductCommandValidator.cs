namespace Market.Application.Modules.Catalog.Products.Commands.Create;

public sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        // Only the request itself is checked here (no database access, see ValidationBehavior).
        // The unique name needs the database, so it is checked by the handler (409).
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv je obavezan.")
            .MaximumLength(ProductEntity.Constraints.NameMaxLength)
            .WithMessage($"Naziv može imati najviše {ProductEntity.Constraints.NameMaxLength} znakova.");

        RuleFor(x => x.Description)
            .MaximumLength(ProductEntity.Constraints.DescriptionMaxLength)
            .WithMessage($"Opis može imati najviše {ProductEntity.Constraints.DescriptionMaxLength} znakova.");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0).WithMessage("Cijena ne može biti negativna.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Cijena može imati najviše 2 decimale i 16 cifara prije zareza.");

        RuleFor(x => x.StockQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("Količina na stanju ne može biti negativna.");

        RuleFor(x => x.CategoryId)
            .GreaterThan(0).WithMessage("Kategorija je obavezna.");

        RuleFor(x => x.Brand)
            .MaximumLength(ProductEntity.Constraints.BrandMaxLength)
            .WithMessage($"Brend može imati najviše {ProductEntity.Constraints.BrandMaxLength} znakova.");

        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("Šifra (SKU) je obavezna.")
            .MaximumLength(ProductEntity.Constraints.SkuMaxLength)
            .WithMessage($"Šifra (SKU) može imati najviše {ProductEntity.Constraints.SkuMaxLength} znakova.");

        RuleFor(x => x.Condition)
            .IsInEnum().WithMessage("Stanje proizvoda nije ispravno.");

        // A used product must have a grade 1–5, a new product must not have one.
        RuleFor(x => x.ConditionGrade)
            .NotNull().WithMessage("Ocjena stanja je obavezna za polovan proizvod.")
            .InclusiveBetween(ProductEntity.Constraints.ConditionGradeMin, ProductEntity.Constraints.ConditionGradeMax)
                .WithMessage($"Ocjena stanja mora biti između {ProductEntity.Constraints.ConditionGradeMin} i {ProductEntity.Constraints.ConditionGradeMax}.")
            .When(x => x.Condition == ProductCondition.Used);

        RuleFor(x => x.ConditionGrade)
            .Null().WithMessage("Nov proizvod nema ocjenu stanja.")
            .When(x => x.Condition == ProductCondition.New);

        RuleFor(x => x.Platform)
            .IsInEnum().WithMessage("Platforma nije ispravna.");

        RuleFor(x => x.WarrantyMonths)
            .InclusiveBetween(0, ProductEntity.Constraints.WarrantyMonthsMax)
                .WithMessage($"Garancija mora biti između 0 i {ProductEntity.Constraints.WarrantyMonthsMax} mjeseci.");
    }
}
