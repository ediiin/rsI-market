using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Dashboard.Queries.ListSalesByProduct;

public sealed class ListSalesByProductQueryHandler(IAppDbContext ctx, TimeProvider timeProvider)
    : IRequestHandler<ListSalesByProductQuery, PageResult<ListSalesByProductQueryDto>>
{
    public async Task<PageResult<ListSalesByProductQueryDto>> Handle(ListSalesByProductQuery request, CancellationToken ct)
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
        var soldItems = ctx.OrderItems
            .AsNoTracking()
            .Where(x => x.Order!.PaidAtUtc >= fromUtc && x.Order.Status != OrderStatusType.Cancelled);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            soldItems = soldItems.Where(x => x.Product!.Name.ToLower().Contains(searchTerm) || x.Product.Sku.ToLower().Contains(searchTerm));
        }

        if (request.CategoryId is not null)
        {
            soldItems = soldItems.Where(x => x.Product!.CategoryId == request.CategoryId
                || x.Product.Category!.ParentCategoryId == request.CategoryId);
        }

        // One row per product, no matter which options were sold.
        var q = soldItems
            .GroupBy(x => new { x.ProductId, x.Product!.Name, x.Product.Sku, CategoryName = x.Product.Category!.Name })
            .Select(g => new ListSalesByProductQueryDto
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.Name,
                Sku = g.Key.Sku,
                CategoryName = g.Key.CategoryName,
                Quantity = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.Total)
            });

        // The column the admin clicked. ProductId is the second key, so products with the same value
        // keep the same order on every page.
        if (request.SortBy == ProductSalesSortBy.Quantity)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.Quantity).ThenByDescending(x => x.ProductId)
                : q.OrderBy(x => x.Quantity).ThenBy(x => x.ProductId);
        }
        else if (request.SortBy == ProductSalesSortBy.ProductName)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.ProductName).ThenByDescending(x => x.ProductId)
                : q.OrderBy(x => x.ProductName).ThenBy(x => x.ProductId);
        }
        else
        {
            // Revenue, also the default when nothing is clicked.
            q = request.SortDescending
                ? q.OrderByDescending(x => x.Revenue).ThenByDescending(x => x.ProductId)
                : q.OrderBy(x => x.Revenue).ThenBy(x => x.ProductId);
        }

        return await PageResult<ListSalesByProductQueryDto>.FromQueryableAsync(q, request.Paging, ct);
    }
}
