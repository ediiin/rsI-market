namespace Market.Application.Modules.Catalog.Promotions.Queries.List;

public sealed class ListPromotionsQueryValidator : AbstractValidator<ListPromotionsQuery>
{
    public ListPromotionsQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListPromotionsQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListPromotionsQuery.SearchMaxLength} znakova.");
    }
}
