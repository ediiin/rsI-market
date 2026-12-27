using Market.Application.Modules.Dashboard.Queries.GetSales;

namespace Market.Application.Modules.Dashboard.Queries.ListSalesByCustomer;

/// <summary>
/// Customers who bought something in the period, the biggest revenue first unless another column is chosen.
/// </summary>
public sealed class ListSalesByCustomerQuery : BasePagedQuery<ListSalesByCustomerQueryDto>
{
    /// <summary>E.g. <c>?period=1</c> for the last 7 days. Default: the last 30 days.</summary>
    public DashboardPeriod Period { get; init; } = DashboardPeriod.Last30Days;

    /// <summary>Search by first and last name or email (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }

    /// <summary>Column to sort by, e.g. <c>?sortBy=LastPurchase</c>. Default: revenue.</summary>
    public CustomerSalesSortBy SortBy { get; init; } = CustomerSalesSortBy.Revenue;

    /// <summary>From the biggest (newest, Z) to the smallest. Default: true.</summary>
    public bool SortDescending { get; init; } = true;
}
