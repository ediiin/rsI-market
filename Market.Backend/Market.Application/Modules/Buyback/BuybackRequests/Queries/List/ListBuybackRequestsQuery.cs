using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.List;

/// <summary>
/// Buyback requests, newest first. The staff gets all of them, a customer only their own.
/// </summary>
public sealed class ListBuybackRequestsQuery : BasePagedQuery<ListBuybackRequestsQueryDto>
{
    /// <summary>Search by reference number or device name (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }

    /// <summary>Only requests of this category; for a main category also those of its subcategories. (optional)</summary>
    public int? ProductCategoryId { get; init; }

    /// <summary>
    /// Only requests in this status, e.g. <c>?status=1</c> for <see cref="BuybackStatus.Submitted"/>. (optional)
    /// </summary>
    public BuybackStatus? Status { get; init; }
}
