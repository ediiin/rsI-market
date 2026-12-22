namespace Market.Application.Modules.Dashboard.Queries.GetSales;

/// <summary>
/// Sales numbers for the dashboard. A sale is a paid order that is not cancelled, and it counts on the day it was paid.
/// </summary>
public sealed class GetSalesDashboardQuery : IRequest<GetSalesDashboardQueryDto>
{
    /// <summary>E.g. <c>?period=1</c> for the last 7 days. Default: the last 30 days.</summary>
    public DashboardPeriod Period { get; init; } = DashboardPeriod.Last30Days;
}
