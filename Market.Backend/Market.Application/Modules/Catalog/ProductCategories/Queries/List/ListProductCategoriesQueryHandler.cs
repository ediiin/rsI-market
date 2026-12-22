namespace Market.Application.Modules.Catalog.ProductCategories.Queries.List;

public sealed class ListProductCategoriesQueryHandler(IAppDbContext ctx)
        : IRequestHandler<ListProductCategoriesQuery, PageResult<ListProductCategoriesQueryDto>>
{
    public async Task<PageResult<ListProductCategoriesQueryDto>> Handle(
        ListProductCategoriesQuery request, CancellationToken ct)
    {
        var q = ctx.ProductCategories.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            q = q.Where(x => x.Name.ToLower().Contains(searchTerm));
        }

        if (request.OnlyEnabled is not null)
            q = q.Where(x => x.IsEnabled == request.OnlyEnabled);

        // Only main categories (e.g. the first level of the shop menu).
        if (request.OnlyRoot == true)
            q = q.Where(x => x.ParentCategoryId == null);

        // Only subcategories of one main category.
        if (request.ParentCategoryId is not null)
            q = q.Where(x => x.ParentCategoryId == request.ParentCategoryId);

        // ThenBy(Id) makes the order stable (Name is not unique), so paging never skips or repeats rows.
        var projectedQuery = q.OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Select(x => new ListProductCategoriesQueryDto
            {
                Id = x.Id,
                Name = x.Name,
                IsEnabled = x.IsEnabled,
                ParentCategoryId = x.ParentCategoryId,
                ParentCategoryName = x.ParentCategory == null ? null : x.ParentCategory.Name
            });

        return await PageResult<ListProductCategoriesQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
