namespace Market.Application.Modules.Sales.Orders.Queries.ListWithItems;

public sealed class ListOrdersWithItemsQueryValidator : AbstractValidator<ListOrdersWithItemsQuery>
{
    public ListOrdersWithItemsQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListOrdersWithItemsQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListOrdersWithItemsQuery.SearchMaxLength} znakova.");
    }
}
