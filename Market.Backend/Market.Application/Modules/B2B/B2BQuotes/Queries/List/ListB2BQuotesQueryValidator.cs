namespace Market.Application.Modules.B2B.B2BQuotes.Queries.List;

public sealed class ListB2BQuotesQueryValidator : AbstractValidator<ListB2BQuotesQuery>
{
    public ListB2BQuotesQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListB2BQuotesQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListB2BQuotesQuery.SearchMaxLength} znakova.");
    }
}
