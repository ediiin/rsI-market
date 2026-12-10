namespace Market.Application.Modules.Catalog.ProductCategories.Commands.Update;

public sealed class UpdateProductCategoryCommandValidator
    : AbstractValidator<UpdateProductCategoryCommand>
{
    public UpdateProductCategoryCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv je obavezan.")
            .MaximumLength(ProductCategoryEntity.Constraints.NameMaxLength)
            .WithMessage($"Naziv može imati najviše {ProductCategoryEntity.Constraints.NameMaxLength} znakova.");

        // Only the format is checked here; whether the parent exists and is a main category needs the database (handler).
        RuleFor(x => x.ParentCategoryId)
            .GreaterThan(0).WithMessage("Nadređena kategorija nije ispravna.")
            .When(x => x.ParentCategoryId is not null);

        // Rule: a category cannot be its own parent (RAM → RAM would be a loop).
        // Both numbers are in the request, so no database is needed and the validator checks it (400).
        RuleFor(x => x.ParentCategoryId)
            .NotEqual(x => x.Id).WithMessage("Kategorija ne može biti sama sebi nadređena.")
            .When(x => x.ParentCategoryId is not null);
    }
}
