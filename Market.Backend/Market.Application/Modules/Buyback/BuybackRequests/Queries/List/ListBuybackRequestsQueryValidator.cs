namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.List;

public sealed class ListBuybackRequestsQueryValidator : AbstractValidator<ListBuybackRequestsQuery>
{
    public ListBuybackRequestsQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListBuybackRequestsQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListBuybackRequestsQuery.SearchMaxLength} znakova.");
    }
}
