namespace Market.Application.Modules.Dashboard.Queries.ListSalesByCustomer;

public sealed class ListSalesByCustomerQueryValidator : AbstractValidator<ListSalesByCustomerQuery>
{
    public ListSalesByCustomerQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListSalesByCustomerQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListSalesByCustomerQuery.SearchMaxLength} znakova.");
    }
}
