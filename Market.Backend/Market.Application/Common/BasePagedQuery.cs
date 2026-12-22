namespace Market.Application.Common;

/// <summary>
/// Base class for list queries with pagination, search, and sorting.
/// </summary>
public abstract class BasePagedQuery<TItem> : IRequest<PageResult<TItem>>
{
    /// <summary>
    /// Longest search text of the lists that have a search: as long as the longest searched column (the street of an address).
    /// </summary>
    public const int SearchMaxLength = 200;

    /// <summary>Pagination parameters (page number and page size).</summary>
    public PageRequest Paging { get; init; } = new();
}