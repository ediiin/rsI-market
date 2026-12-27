using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Dashboard.Queries.ListSalesByCustomer;

public sealed class ListSalesByCustomerQueryHandler(IAppDbContext ctx, TimeProvider timeProvider)
    : IRequestHandler<ListSalesByCustomerQuery, PageResult<ListSalesByCustomerQueryDto>>
{
    public async Task<PageResult<ListSalesByCustomerQueryDto>> Handle(ListSalesByCustomerQuery request, CancellationToken ct)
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

        // The same sales as in GetSalesDashboardQueryHandler, so all rows together give the revenue at the top of the dashboard.
        var sales = ctx.Orders
            .AsNoTracking()
            .Where(x => x.PaidAtUtc >= fromUtc && x.Status != OrderStatusType.Cancelled);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            sales = sales.Where(x => (x.MarketUser!.Firstname + " " + x.MarketUser.Lastname).ToLower().Contains(searchTerm)
                || x.MarketUser.Email.ToLower().Contains(searchTerm));
        }

        // One row per customer.
        var q = sales
            .GroupBy(x => new { x.MarketUserId, x.MarketUser!.Firstname, x.MarketUser.Lastname, x.MarketUser.Email })
            .Select(g => new ListSalesByCustomerQueryDto
            {
                CustomerId = g.Key.MarketUserId,
                CustomerName = g.Key.Firstname + " " + g.Key.Lastname,
                Email = g.Key.Email,
                SalesCount = g.Count(),
                LastPurchaseAtUtc = g.Max(x => x.PaidAtUtc!.Value),
                Revenue = g.Sum(x => x.TotalAmount - x.DeliveryPrice)
            });

        // The column the admin clicked. CustomerId is the second key, so customers with the same value
        // keep the same order on every page.
        if (request.SortBy == CustomerSalesSortBy.SalesCount)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.SalesCount).ThenByDescending(x => x.CustomerId)
                : q.OrderBy(x => x.SalesCount).ThenBy(x => x.CustomerId);
        }
        else if (request.SortBy == CustomerSalesSortBy.LastPurchase)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.LastPurchaseAtUtc).ThenByDescending(x => x.CustomerId)
                : q.OrderBy(x => x.LastPurchaseAtUtc).ThenBy(x => x.CustomerId);
        }
        else if (request.SortBy == CustomerSalesSortBy.CustomerName)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.CustomerName).ThenByDescending(x => x.CustomerId)
                : q.OrderBy(x => x.CustomerName).ThenBy(x => x.CustomerId);
        }
        else
        {
            // Revenue, also the default when nothing is clicked.
            q = request.SortDescending
                ? q.OrderByDescending(x => x.Revenue).ThenByDescending(x => x.CustomerId)
                : q.OrderBy(x => x.Revenue).ThenBy(x => x.CustomerId);
        }

        return await PageResult<ListSalesByCustomerQueryDto>.FromQueryableAsync(q, request.Paging, ct);
    }
}
