namespace Market.Application.Modules.Dashboard.Queries.ListSalesByProduct;

public sealed class ListSalesByProductQueryValidator : AbstractValidator<ListSalesByProductQuery>
{
    public ListSalesByProductQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListSalesByProductQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListSalesByProductQuery.SearchMaxLength} znakova.");
    }
}
