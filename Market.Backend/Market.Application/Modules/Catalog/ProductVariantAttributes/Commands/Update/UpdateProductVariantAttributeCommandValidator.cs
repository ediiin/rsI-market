namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Update;

public sealed class UpdateProductVariantAttributeCommandValidator : AbstractValidator<UpdateProductVariantAttributeCommand>
{
    public UpdateProductVariantAttributeCommandValidator()
    {
        // Only the request itself is checked here (no database access).
        // Missing attribute and duplicate name need the database, so the handler checks them.
        RuleFor(x => x.Id).GreaterThan(0);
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
