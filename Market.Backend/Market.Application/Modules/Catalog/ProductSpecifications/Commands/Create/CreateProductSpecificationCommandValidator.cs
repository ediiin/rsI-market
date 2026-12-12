namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Create;

public sealed class CreateProductSpecificationCommandValidator : AbstractValidator<CreateProductSpecificationCommand>
{
    public CreateProductSpecificationCommandValidator()
    {
        // Only the request itself is checked here (no database access).
        // Missing product, duplicate name and the limit need the database, so the handler checks them.
        RuleFor(x => x.ProductId).GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv specifikacije je obavezan.")
            .MaximumLength(ProductSpecificationEntity.Constraints.NameMaxLength)
                .WithMessage($"Naziv specifikacije može imati najviše {ProductSpecificationEntity.Constraints.NameMaxLength} znakova.");

        RuleFor(x => x.Value)
            .NotEmpty().WithMessage("Vrijednost specifikacije je obavezna.")
            .MaximumLength(ProductSpecificationEntity.Constraints.ValueMaxLength)
                .WithMessage($"Vrijednost specifikacije može imati najviše {ProductSpecificationEntity.Constraints.ValueMaxLength} znakova.");
    }
}
