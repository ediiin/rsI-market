using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Dashboard.Queries.GetPerformance;

public sealed class GetPerformanceDashboardQueryHandler(IAppDbContext ctx, TimeProvider timeProvider)
    : IRequestHandler<GetPerformanceDashboardQuery, GetPerformanceDashboardQueryDto>
{
    public async Task<GetPerformanceDashboardQueryDto> Handle(GetPerformanceDashboardQuery request, CancellationToken ct)
    {
        #region Period

        // The same periods as in GetSalesDashboardQueryHandler: days start at midnight by the clock in the store.
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(AppointmentEntity.Constraints.TimeZoneId);
        var today = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, timeZone).Date;

        DateTime from;

        if (request.Period == DashboardPeriod.ThisYear)
            from = new DateTime(today.Year, 1, 1);
        else if (request.Period == DashboardPeriod.Last7Days)
            from = today.AddDays(-6); // today is one of the days
        else
            from = today.AddDays(-29);

        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(from, timeZone);

        #endregion

        #region Times

        // Each row is one finished job with its start and end. The start is null for old data without history.
        var completedOrders = await ctx.OrderStatusHistories
            .AsNoTracking()
            .Where(x => x.Status == OrderStatusType.Completed && x.ChangedAtUtc >= fromUtc)
            .Select(x => new
            {
                StartUtc = x.Order.StatusHistory
                    .Where(h => h.Status == OrderStatusType.Confirmed)
                    .Min(h => (DateTime?)h.ChangedAtUtc),
                EndUtc = x.ChangedAtUtc
            })
            .Where(x => x.StartUtc != null)
            .ToListAsync(ct);

        var b2bAnswers = await ctx.B2BQuoteStatusHistories
            .AsNoTracking()
            .Where(x => (x.Status == B2BQuoteStatus.Offered || x.Status == B2BQuoteStatus.Rejected) && x.ChangedAtUtc >= fromUtc)
            .Select(x => new
            {
                StartUtc = x.B2BQuote.StatusHistory
                    .Where(h => h.Status == B2BQuoteStatus.Submitted)
                    .Min(h => (DateTime?)h.ChangedAtUtc),
                EndUtc = x.ChangedAtUtc
            })
            .Where(x => x.StartUtc != null)
            .ToListAsync(ct);

        // An approved request can still be rejected in the store. That is not the first answer, so it does not count.
        var buybackAnswers = await ctx.BuybackStatusHistories
            .AsNoTracking()
            .Where(x => x.ChangedAtUtc >= fromUtc
                && (x.Status == BuybackStatus.PreApproved
                    || (x.Status == BuybackStatus.Rejected
                        && !x.BuybackRequest.StatusHistory.Any(h => h.Status == BuybackStatus.PreApproved))))
            .Select(x => new
            {
                StartUtc = x.BuybackRequest.StatusHistory
                    .Where(h => h.Status == BuybackStatus.Submitted)
                    .Min(h => (DateTime?)h.ChangedAtUtc),
                EndUtc = x.ChangedAtUtc
            })
            .Where(x => x.StartUtc != null)
            .ToListAsync(ct);

        // The average of an empty list does not exist, so it stays null.
        double? orderCompletionHours = null;
        double? b2bAnswerHours = null;
        double? buybackAnswerHours = null;

        if (completedOrders.Count > 0)
            orderCompletionHours = Math.Round(completedOrders.Average(x => (x.EndUtc - x.StartUtc!.Value).TotalHours), 1);

        if (b2bAnswers.Count > 0)
            b2bAnswerHours = Math.Round(b2bAnswers.Average(x => (x.EndUtc - x.StartUtc!.Value).TotalHours), 1);

        if (buybackAnswers.Count > 0)
            buybackAnswerHours = Math.Round(buybackAnswers.Average(x => (x.EndUtc - x.StartUtc!.Value).TotalHours), 1);

        #endregion

        #region Cancelled orders

        var orders = ctx.Orders
            .AsNoTracking()
            .Where(x => x.OrderedAtUtc >= fromUtc);

        var ordersCount = await orders.CountAsync(ct);
        var cancelledCount = await orders.CountAsync(x => x.Status == OrderStatusType.Cancelled, ct);

        double? cancelledOrdersPercent = null;

        if (ordersCount > 0)
            cancelledOrdersPercent = Math.Round(100.0 * cancelledCount / ordersCount, 1);

        #endregion

        return new GetPerformanceDashboardQueryDto
        {
            From = DateOnly.FromDateTime(from),
            To = DateOnly.FromDateTime(today),
            OrderCompletionHours = orderCompletionHours,
            B2BAnswerHours = b2bAnswerHours,
            BuybackAnswerHours = buybackAnswerHours,
            CancelledOrdersPercent = cancelledOrdersPercent
        };
    }
}
