using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.List;

/// <summary>
/// Buyback requests, newest first. The staff gets all of them, a customer only their own.
/// </summary>
public sealed class ListBuybackRequestsQuery : BasePagedQuery<ListBuybackRequestsQueryDto>
{
    /// <summary>
    /// Only requests in this status, e.g. <c>?status=1</c> for <see cref="BuybackStatus.Submitted"/>. (optional)
    /// </summary>
    public BuybackStatus? Status { get; init; }
}
