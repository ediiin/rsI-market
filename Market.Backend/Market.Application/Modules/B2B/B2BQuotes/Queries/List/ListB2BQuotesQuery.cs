using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Queries.List;

/// <summary>
/// B2B requests, newest first. The staff gets all of them, a customer only their own.
/// </summary>
public sealed class ListB2BQuotesQuery : BasePagedQuery<ListB2BQuotesQueryDto>
{
    /// <summary>Search by reference number or company name (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }

    /// <summary>
    /// Only requests in this status, e.g. <c>?status=1</c> for <see cref="B2BQuoteStatus.Submitted"/>. (optional)
    /// </summary>
    public B2BQuoteStatus? Status { get; init; }
}
