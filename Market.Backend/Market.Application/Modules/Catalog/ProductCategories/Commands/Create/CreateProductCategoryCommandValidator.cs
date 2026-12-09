namespace Market.Application.Modules.Catalog.ProductCategories.Commands.Create;

public sealed class CreateProductCategoryCommandValidator
    : AbstractValidator<CreateProductCategoryCommand>
{
    public CreateProductCategoryCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv je obavezan.")
            .MaximumLength(ProductCategoryEntity.Constraints.NameMaxLength).WithMessage($"Naziv može imati najviše {ProductCategoryEntity.Constraints.NameMaxLength} znakova.");

        // Only the format is checked here; whether the parent exists and is a main category needs the database (handler).
        RuleFor(x => x.ParentCategoryId)
            .GreaterThan(0).WithMessage("Nadređena kategorija nije ispravna.")
            .When(x => x.ParentCategoryId is not null);
    }
}
