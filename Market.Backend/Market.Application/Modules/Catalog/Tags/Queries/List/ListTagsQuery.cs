namespace Market.Application.Modules.Catalog.Tags.Queries.List;

public sealed class ListTagsQuery : BasePagedQuery<ListTagsQueryDto>
{
    /// <summary>Search by tag name (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }
}
