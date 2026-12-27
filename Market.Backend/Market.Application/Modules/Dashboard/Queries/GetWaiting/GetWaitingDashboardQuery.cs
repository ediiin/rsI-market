namespace Market.Application.Modules.Dashboard.Queries.GetWaiting;

/// <summary>
/// What waits for the shop right now. There is no period: old work that is not done still waits.
/// </summary>
public sealed class GetWaitingDashboardQuery : IRequest<GetWaitingDashboardQueryDto>
{
}
