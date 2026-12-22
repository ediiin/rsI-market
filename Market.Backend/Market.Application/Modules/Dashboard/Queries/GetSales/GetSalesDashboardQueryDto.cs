namespace Market.Application.Modules.Dashboard.Queries.GetSales;

public sealed class GetSalesDashboardQueryDto
{
    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }

    /// <summary>First and last day of the period the numbers are compared with.</summary>
    public required DateOnly PreviousFrom { get; init; }
    public required DateOnly PreviousTo { get; init; }

    /// <summary>Price of the sold goods in KM, without delivery.</summary>
    public required GetSalesDashboardQueryDtoNumber Revenue { get; init; }
    public required GetSalesDashboardQueryDtoNumber SalesCount { get; init; }
    public required GetSalesDashboardQueryDtoNumber AverageSale { get; init; }
    public required GetSalesDashboardQueryDtoNumber NewCustomers { get; init; }

    /// <summary>One point per day, or per month for the year. A day without sales is 0.</summary>
    public required List<GetSalesDashboardQueryDtoPoint> RevenueChart { get; init; }

    public required List<GetSalesDashboardQueryDtoProduct> TopProducts { get; init; }

    /// <summary>Main categories; the sales of a subcategory are in its main category.</summary>
    public required List<GetSalesDashboardQueryDtoCategory> RevenueByCategory { get; init; }
}

/// <summary>
/// One big number on the dashboard, with the same number from the previous period.
/// </summary>
public sealed class GetSalesDashboardQueryDtoNumber
{
    public required decimal Current { get; init; }
    public required decimal Previous { get; init; }

    /// <summary>E.g. 18 = 18 % more than before. Null when there was nothing before, so there is nothing to compare with.</summary>
    public decimal? ChangePercent => Previous == 0 ? null : Math.Round((Current - Previous) / Previous * 100, 1, MidpointRounding.AwayFromZero);
}

public sealed class GetSalesDashboardQueryDtoPoint
{
    /// <summary>The day, or the first day of the month.</summary>
    public required DateOnly Date { get; init; }
    public required decimal Revenue { get; init; }
}

public sealed class GetSalesDashboardQueryDtoProduct
{
    public required int ProductId { get; init; }
    public required string ProductName { get; init; }
    public required decimal Quantity { get; init; }
    public required decimal Revenue { get; init; }
}

public sealed class GetSalesDashboardQueryDtoCategory
{
    public required int CategoryId { get; init; }
    public required string CategoryName { get; init; }
    public required decimal Revenue { get; init; }
}
