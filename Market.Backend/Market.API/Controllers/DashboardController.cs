using Market.Application.Modules.Dashboard.Queries.GetSales;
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
}
