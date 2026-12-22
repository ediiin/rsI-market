namespace Market.Application.Modules.Sales.Orders.Queries.List;

public sealed class ListOrdersQueryValidator : AbstractValidator<ListOrdersQuery>
{
    public ListOrdersQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListOrdersQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListOrdersQuery.SearchMaxLength} znakova.");
    }
}
