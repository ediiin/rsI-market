using Market.Application.Modules.Dashboard.Queries.GetSales;

namespace Market.Application.Modules.Dashboard.Queries.ListSalesByProduct;

/// <summary>
/// Products sold in the period, the biggest revenue first unless another column is chosen.
/// </summary>
public sealed class ListSalesByProductQuery : BasePagedQuery<ListSalesByProductQueryDto>
{
    /// <summary>E.g. <c>?period=1</c> for the last 7 days. Default: the last 30 days.</summary>
    public DashboardPeriod Period { get; init; } = DashboardPeriod.Last30Days;

    /// <summary>Search by product name or SKU (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }

    /// <summary>Only products from this category. A main category includes its subcategories. (optional)</summary>
    public int? CategoryId { get; init; }

    /// <summary>Column to sort by, e.g. <c>?sortBy=Quantity</c>. Default: revenue.</summary>
    public ProductSalesSortBy SortBy { get; init; } = ProductSalesSortBy.Revenue;

    /// <summary>From the biggest (Z) to the smallest. Default: true.</summary>
    public bool SortDescending { get; init; } = true;
}
