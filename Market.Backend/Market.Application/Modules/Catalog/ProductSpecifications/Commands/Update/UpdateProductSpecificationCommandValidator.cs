namespace Market.Application.Modules.Catalog.ProductSpecifications.Commands.Update;

public sealed class UpdateProductSpecificationCommandValidator : AbstractValidator<UpdateProductSpecificationCommand>
{
    public UpdateProductSpecificationCommandValidator()
    {
        // Only the request itself is checked here (no database access).
        // Missing specification and duplicate name need the database, so the handler checks them.
        RuleFor(x => x.Id).GreaterThan(0);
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
