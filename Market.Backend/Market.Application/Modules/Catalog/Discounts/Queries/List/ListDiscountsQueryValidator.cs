namespace Market.Application.Modules.Catalog.Discounts.Queries.List;

public sealed class ListDiscountsQueryValidator : AbstractValidator<ListDiscountsQuery>
{
    public ListDiscountsQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListDiscountsQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListDiscountsQuery.SearchMaxLength} znakova.");
    }
}
