using Market.Application.Modules.Dashboard.Queries.GetPerformance;
using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Application.Modules.Dashboard.Queries.GetWaiting;
using Market.Shared.Constants;

namespace Market.API.Controllers;

/// <summary>
/// Numbers about the business. Only the administrator has access.
/// </summary>
[ApiController]
[Route("[controller]")]
[Authorize(Policy = PolicyNames.Admin)]
public class DashboardController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Sales in the chosen period (1 = last 7 days, 2 = last 30 days, 3 = this year), compared with the period before it.
    /// </summary>
    [HttpGet("sales")]
    public async Task<GetSalesDashboardQueryDto> GetSales([FromQuery] GetSalesDashboardQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    /// <summary>
    /// What waits for the shop right now: orders, refunds, requests and products low on stock.
    /// </summary>
    [HttpGet("waiting")]
    public async Task<GetWaitingDashboardQueryDto> GetWaiting(CancellationToken ct)
    {
        var result = await sender.Send(new GetWaitingDashboardQuery(), ct);
        return result;
    }

    /// <summary>
    /// How fast the shop works in the chosen period (1 = last 7 days, 2 = last 30 days, 3 = this year). Times are in hours.
    /// </summary>
    [HttpGet("performance")]
    public async Task<GetPerformanceDashboardQueryDto> GetPerformance([FromQuery] GetPerformanceDashboardQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }
}
