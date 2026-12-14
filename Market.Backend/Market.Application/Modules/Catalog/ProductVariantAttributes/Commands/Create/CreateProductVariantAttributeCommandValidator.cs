namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Create;

public sealed class CreateProductVariantAttributeCommandValidator : AbstractValidator<CreateProductVariantAttributeCommand>
{
    public CreateProductVariantAttributeCommandValidator()
    {
        // Only the request itself is checked here (no database access).
        // Missing option, duplicate name and the limit need the database, so the handler checks them.
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.VariantId).GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv atributa je obavezan.")
            .MaximumLength(ProductVariantAttributeEntity.Constraints.NameMaxLength)
                .WithMessage($"Naziv atributa može imati najviše {ProductVariantAttributeEntity.Constraints.NameMaxLength} znakova.");

        RuleFor(x => x.Value)
            .NotEmpty().WithMessage("Vrijednost atributa je obavezna.")
            .MaximumLength(ProductVariantAttributeEntity.Constraints.ValueMaxLength)
                .WithMessage($"Vrijednost atributa može imati najviše {ProductVariantAttributeEntity.Constraints.ValueMaxLength} znakova.");
    }
}
