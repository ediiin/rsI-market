namespace Market.Application.Modules.Catalog.Tags.Queries.List;

public sealed class ListTagsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<ListTagsQuery, PageResult<ListTagsQueryDto>>
{
    public async Task<PageResult<ListTagsQueryDto>> Handle(ListTagsQuery request, CancellationToken ct)
    {
        var q = ctx.Tags.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            q = q.Where(x => x.Name.ToLower().Contains(searchTerm));
        }

        // Name is unique among non-deleted tags, so the order is already stable.
        var projectedQuery = q.OrderBy(x => x.Name)
            .Select(x => new ListTagsQueryDto
            {
                Id = x.Id,
                Name = x.Name
            });

        return await PageResult<ListTagsQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}