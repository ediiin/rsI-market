namespace Market.Application.Modules.Catalog.Products.Queries.Suggestions;

public sealed class ListProductSuggestionsQueryValidator : AbstractValidator<ListProductSuggestionsQuery>
{
    /// <summary>One letter would match almost every product.</summary>
    private const int MinTermLength = 2;

    public ListProductSuggestionsQueryValidator()
    {
        RuleFor(x => x.Term)
            .Must(x => x.Trim().Length >= MinTermLength).WithMessage($"Unesite najmanje {MinTermLength} znaka.")
            .MaximumLength(ProductEntity.Constraints.NameMaxLength).WithMessage($"Pretraga može imati najviše {ProductEntity.Constraints.NameMaxLength} znakova.");
    }
}
