namespace Market.Application.Modules.Catalog.Tags.Queries.List;

public sealed class ListTagsQueryValidator : AbstractValidator<ListTagsQuery>
{
    public ListTagsQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListTagsQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListTagsQuery.SearchMaxLength} znakova.");
    }
}
