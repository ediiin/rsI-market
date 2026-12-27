namespace Market.Application.Modules.Dashboard.Queries.GetPerformance;

/// <summary>
/// Every number is null when there was nothing to measure in the period.
/// </summary>
public sealed class GetPerformanceDashboardQueryDto
{
    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }

    /// <summary>Average time from confirmed to completed, for orders completed in the period.</summary>
    public required double? OrderCompletionHours { get; init; }

    /// <summary>Average time until a B2B request got an offer or was rejected.</summary>
    public required double? B2BAnswerHours { get; init; }

    /// <summary>Average time until a buyback request was approved or rejected for the first time.</summary>
    public required double? BuybackAnswerHours { get; init; }

    /// <summary>Of all orders made in the period, e.g. 6.5 = 6.5 %.</summary>
    public required double? CancelledOrdersPercent { get; init; }
}
