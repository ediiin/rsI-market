namespace Market.Application.Modules.Catalog.ProductVariantAttributes.Queries.List;

public sealed class ListProductVariantAttributesQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListProductVariantAttributesQuery, PageResult<ListProductVariantAttributesQueryDto>>
{
    public async Task<PageResult<ListProductVariantAttributesQueryDto>> Handle(
        ListProductVariantAttributesQuery request, CancellationToken ct)
    {
        var q = ctx.ProductVariantAttributes.AsNoTracking();

        // Customers get only values that can return a product: enabled option, product and category.
        if (!currentUser.IsAdmin)
        {
            q = q.Where(x => x.ProductVariant.IsEnabled
                && x.ProductVariant.Product.IsEnabled
                && x.ProductVariant.Product.Category!.IsEnabled);
        }

        if (request.CategoryId is not null)
        {
            q = q.Where(x => x.ProductVariant.Product.CategoryId == request.CategoryId
                || x.ProductVariant.Product.Category!.ParentCategoryId == request.CategoryId);
        }

        // Many options can be "Boja = Crna", but the filter shows it once (Distinct).
        // A pair is unique after Distinct, so ordering by both columns is already stable.
        var projectedQuery = q
            .Select(x => new { x.Name, x.Value })
            .Distinct()
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Value)
            .Select(x => new ListProductVariantAttributesQueryDto
            {
                Name = x.Name,
                Value = x.Value
            });

        return await PageResult<ListProductVariantAttributesQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
