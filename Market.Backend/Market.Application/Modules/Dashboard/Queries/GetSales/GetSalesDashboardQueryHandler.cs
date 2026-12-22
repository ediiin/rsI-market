using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Dashboard.Queries.GetSales;

public sealed class GetSalesDashboardQueryHandler(IAppDbContext ctx, TimeProvider timeProvider)
    : IRequestHandler<GetSalesDashboardQuery, GetSalesDashboardQueryDto>
{
    /// <summary>Number of products in the list of best sellers.</summary>
    private const int TopProductsCount = 5;

    public async Task<GetSalesDashboardQueryDto> Handle(GetSalesDashboardQuery request, CancellationToken ct)
    {
        #region Period

        // A day starts at midnight by the clock in the store, the database has UTC.
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(AppointmentEntity.Constraints.TimeZoneId);
        var today = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, timeZone).Date;

        var isYear = request.Period == DashboardPeriod.ThisYear;

        // The previous period is the same period moved back by 7 days, 30 days or a year.
        // It ends at this same time of day, because today is not over yet.
        DateTime from;
        DateTime previousFrom;
        DateTime previousToUtc;

        if (isYear)
        {
            from = new DateTime(today.Year, 1, 1);
            previousFrom = from.AddYears(-1);
            previousToUtc = nowUtc.AddYears(-1);
        }
        else
        {
            var days = request.Period == DashboardPeriod.Last7Days ? 7 : 30;

            from = today.AddDays(1 - days); // today is one of the days
            previousFrom = from.AddDays(-days);
            previousToUtc = nowUtc.AddDays(-days);
        }

        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(from, timeZone);
        var previousFromUtc = TimeZoneInfo.ConvertTimeToUtc(previousFrom, timeZone);

        #endregion

        #region Numbers

        // Money is returned only for cancelled orders, so refunded orders are left out here too.
        var allSales = ctx.Orders
            .AsNoTracking()
            .Where(x => x.PaidAtUtc != null && x.Status != OrderStatusType.Cancelled);

        var sales = await allSales
            .Where(x => x.PaidAtUtc >= fromUtc)
            .Select(x => new { x.PaidAtUtc, Revenue = x.TotalAmount - x.DeliveryPrice })
            .ToListAsync(ct);

        var previousSales = await allSales
            .Where(x => x.PaidAtUtc >= previousFromUtc && x.PaidAtUtc <= previousToUtc)
            .Select(x => new { Revenue = x.TotalAmount - x.DeliveryPrice })
            .ToListAsync(ct);

        var revenue = sales.Sum(x => x.Revenue);
        var previousRevenue = previousSales.Sum(x => x.Revenue);

        var customers = ctx.Users
            .AsNoTracking()
            .Where(x => !x.IsAdmin && !x.IsManager && !x.IsEmployee);

        var newCustomers = await customers.CountAsync(x => x.CreatedAtUtc >= fromUtc, ct);
        var previousNewCustomers = await customers
            .CountAsync(x => x.CreatedAtUtc >= previousFromUtc && x.CreatedAtUtc <= previousToUtc, ct);

        #endregion

        #region Chart

        // Every day (or month) gets a point, also one without sales, so the line has no gaps.
        var revenueChart = new List<GetSalesDashboardQueryDtoPoint>();
        var start = from;

        while (start <= today)
        {
            var end = isYear ? start.AddMonths(1) : start.AddDays(1);
            var startUtc = TimeZoneInfo.ConvertTimeToUtc(start, timeZone);
            var endUtc = TimeZoneInfo.ConvertTimeToUtc(end, timeZone);

            revenueChart.Add(new GetSalesDashboardQueryDtoPoint
            {
                Date = DateOnly.FromDateTime(start),
                Revenue = sales.Where(x => x.PaidAtUtc >= startUtc && x.PaidAtUtc < endUtc).Sum(x => x.Revenue)
            });

            start = end;
        }

        #endregion

        #region Products and categories

        var soldItems = ctx.OrderItems
            .AsNoTracking()
            .Where(x => x.Order!.PaidAtUtc >= fromUtc && x.Order.Status != OrderStatusType.Cancelled);

        // All options of one product are counted together.
        var topProducts = await soldItems
            .GroupBy(x => new { x.ProductId, x.Product!.Name })
            .Select(g => new GetSalesDashboardQueryDtoProduct
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.Name,
                Quantity = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.Total)
            })
            .OrderByDescending(x => x.Quantity)
            .ThenByDescending(x => x.Revenue)
            .ThenBy(x => x.ProductId)
            .Take(TopProductsCount)
            .ToListAsync(ct);

        var revenueByCategory = await soldItems
            .GroupBy(x => new
            {
                Id = x.Product!.Category!.ParentCategoryId ?? x.Product.CategoryId,
                Name = x.Product.Category.ParentCategory == null ? x.Product.Category.Name : x.Product.Category.ParentCategory.Name
            })
            .Select(g => new GetSalesDashboardQueryDtoCategory
            {
                CategoryId = g.Key.Id,
                CategoryName = g.Key.Name,
                Revenue = g.Sum(x => x.Total)
            })
            .OrderByDescending(x => x.Revenue)
            .ThenBy(x => x.CategoryId)
            .ToListAsync(ct);

        #endregion

        return new GetSalesDashboardQueryDto
        {
            From = DateOnly.FromDateTime(from),
            To = DateOnly.FromDateTime(today),
            PreviousFrom = DateOnly.FromDateTime(previousFrom),
            PreviousTo = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(previousToUtc, timeZone)),
            Revenue = new GetSalesDashboardQueryDtoNumber { Current = revenue, Previous = previousRevenue },
            SalesCount = new GetSalesDashboardQueryDtoNumber { Current = sales.Count, Previous = previousSales.Count },
            AverageSale = new GetSalesDashboardQueryDtoNumber
            {
                Current = sales.Count == 0 ? 0 : Math.Round(revenue / sales.Count, 2, MidpointRounding.AwayFromZero),
                Previous = previousSales.Count == 0 ? 0 : Math.Round(previousRevenue / previousSales.Count, 2, MidpointRounding.AwayFromZero)
            },
            NewCustomers = new GetSalesDashboardQueryDtoNumber { Current = newCustomers, Previous = previousNewCustomers },
            RevenueChart = revenueChart,
            TopProducts = topProducts,
            RevenueByCategory = revenueByCategory
        };
    }
}
