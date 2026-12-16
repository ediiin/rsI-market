namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.List;

public sealed class ListBuybackRequestsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListBuybackRequestsQuery, PageResult<ListBuybackRequestsQueryDto>>
{
    public async Task<PageResult<ListBuybackRequestsQueryDto>> Handle(ListBuybackRequestsQuery request, CancellationToken ct)
    {
        var q = ctx.BuybackRequests.AsNoTracking();

        // The staff sees all requests, a customer only their own.
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
        {
            q = q.Where(x => x.MarketUserId == currentUser.UserId);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            q = q.Where(x => x.ReferenceNumber.ToLower().Contains(searchTerm) || x.DeviceName.ToLower().Contains(searchTerm));
        }

        // A main category also includes its subcategories.
        if (request.ProductCategoryId is not null)
        {
            q = q.Where(x => x.ProductCategoryId == request.ProductCategoryId
                || x.ProductCategory.ParentCategoryId == request.ProductCategoryId);
        }

        if (request.Status is not null)
        {
            q = q.Where(x => x.Status == request.Status);
        }

        // Newest first; ThenByDescending(Id) keeps the order stable when two requests have the same time.
        var projectedQuery = q
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListBuybackRequestsQueryDto
            {
                Id = x.Id,
                ReferenceNumber = x.ReferenceNumber,
                CustomerName = x.MarketUser.Firstname + " " + x.MarketUser.Lastname,
                DeviceName = x.DeviceName,
                ProductCategoryName = x.ProductCategory.Name,
                Status = x.Status,
                ExpectedPrice = x.ExpectedPrice,
                EstimatedPrice = x.EstimatedPrice,
                PhotoUrl = x.Photos.OrderBy(p => p.Id).Select(p => p.ImageUrl).FirstOrDefault(),
                CreatedAtUtc = x.CreatedAtUtc
            });

        return await PageResult<ListBuybackRequestsQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
