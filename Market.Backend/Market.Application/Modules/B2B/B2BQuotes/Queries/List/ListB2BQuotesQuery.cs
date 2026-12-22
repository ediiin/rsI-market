using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Queries.List;

/// <summary>
/// B2B requests, newest first unless another column is chosen. The staff gets all of them, a customer only their own.
/// </summary>
public sealed class ListB2BQuotesQuery : BasePagedQuery<ListB2BQuotesQueryDto>
{
    /// <summary>Search by reference number or company name (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }

    /// <summary>
    /// Only requests in this status, e.g. <c>?status=1</c> for <see cref="B2BQuoteStatus.Submitted"/>. (optional)
    /// </summary>
    public B2BQuoteStatus? Status { get; init; }

    /// <summary>Column to sort by, e.g. <c>?sortBy=TotalAmount</c>. Default: when the request arrived.</summary>
    public B2BQuoteSortBy SortBy { get; init; } = B2BQuoteSortBy.CreatedAt;

    /// <summary>From the biggest (newest, Z) to the smallest. Default: true, so the newest requests come first.</summary>
    public bool SortDescending { get; init; } = true;
}
