namespace Market.Application.Modules.B2B.B2BQuotes.Queries.List;

public sealed class ListB2BQuotesQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListB2BQuotesQuery, PageResult<ListB2BQuotesQueryDto>>
{
    public async Task<PageResult<ListB2BQuotesQueryDto>> Handle(ListB2BQuotesQuery request, CancellationToken ct)
    {
        var q = ctx.B2BQuotes.AsNoTracking();

        // The staff sees all requests, a customer only their own.
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
        {
            q = q.Where(x => x.MarketUserId == currentUser.UserId);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            q = q.Where(x => x.ReferenceNumber.ToLower().Contains(searchTerm) || x.CompanyName.ToLower().Contains(searchTerm));
        }

        if (request.Status is not null)
        {
            q = q.Where(x => x.Status == request.Status);
        }

        // Newest first; ThenByDescending(Id) keeps the order stable when two requests have the same time.
        var projectedQuery = q
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListB2BQuotesQueryDto
            {
                Id = x.Id,
                ReferenceNumber = x.ReferenceNumber,
                CompanyName = x.CompanyName,
                CustomerName = x.MarketUser.Firstname + " " + x.MarketUser.Lastname,
                Status = x.Status,
                ItemCount = x.Items.Count,
                TotalAmount = x.TotalAmount,
                ValidUntilUtc = x.ValidUntilUtc,
                CreatedAtUtc = x.CreatedAtUtc
            });

        return await PageResult<ListB2BQuotesQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
