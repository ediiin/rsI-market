namespace Market.Application.Modules.Catalog.Discounts.Queries.List;

public sealed class ListDiscountsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<ListDiscountsQuery, PageResult<ListDiscountsQueryDto>>
{
    public async Task<PageResult<ListDiscountsQueryDto>> Handle(ListDiscountsQuery request, CancellationToken ct)
    {
        var q = ctx.Discounts.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            q = q.Where(x => x.Name.ToLower().Contains(searchTerm));
        }

        if(request.IsActive is not null)
        {
            q = q.Where(x => x.IsActive == request.IsActive);
        }

        // Newest first; ThenByDescending(Id) makes the order stable, because more discounts can start at the same moment.
        var projectedQuery = q.OrderByDescending(x => x.StartsAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListDiscountsQueryDto
            {
                Id = x.Id,
                Name = x.Name,
                Percent = x.Percent,
                ProductId = x.ProductId,
                ProductName = x.Product == null ? null : x.Product.Name,
                CategoryId = x.CategoryId,
                CategoryName = x.Category == null ? null : x.Category.Name,
                StartsAtUtc = x.StartsAtUtc,
                EndsAtUtc = x.EndsAtUtc,
                IsActive = x.IsActive
            });

        return await PageResult<ListDiscountsQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
