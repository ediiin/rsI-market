namespace Market.Application.Modules.Catalog.ProductCategories.Queries.List;

public sealed class ListProductCategoriesQueryValidator : AbstractValidator<ListProductCategoriesQuery>
{
    public ListProductCategoriesQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListProductCategoriesQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListProductCategoriesQuery.SearchMaxLength} znakova.");
    }
}
