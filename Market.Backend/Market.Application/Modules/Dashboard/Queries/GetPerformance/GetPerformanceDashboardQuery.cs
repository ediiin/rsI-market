using Market.Application.Modules.Dashboard.Queries.GetSales;

namespace Market.Application.Modules.Dashboard.Queries.GetPerformance;

/// <summary>
/// How fast the shop works. The times come from the status history, so old orders without it are left out.
/// </summary>
public sealed class GetPerformanceDashboardQuery : IRequest<GetPerformanceDashboardQueryDto>
{
    /// <summary>E.g. <c>?period=1</c> for the last 7 days. Default: the last 30 days.</summary>
    public DashboardPeriod Period { get; init; } = DashboardPeriod.Last30Days;
}
