namespace Market.Application.Modules.Dashboard.Queries.GetSales;

/// <summary>
/// Period the administrator chose on the dashboard. Today is always the last day of it.
/// </summary>
public enum DashboardPeriod
{
    Last7Days = 1,
    Last30Days = 2,

    /// <summary>From January 1st to today.</summary>
    ThisYear = 3
}
