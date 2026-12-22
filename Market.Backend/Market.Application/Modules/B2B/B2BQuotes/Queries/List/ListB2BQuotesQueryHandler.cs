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

        // The column the staff clicked. Id is the second key, so requests with the same value
        // (e.g. the same amount) keep the same order on every page.
        if (request.SortBy == B2BQuoteSortBy.TotalAmount)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.TotalAmount).ThenByDescending(x => x.Id)
                : q.OrderBy(x => x.TotalAmount).ThenBy(x => x.Id);
        }
        else if (request.SortBy == B2BQuoteSortBy.ValidUntil)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.ValidUntilUtc).ThenByDescending(x => x.Id)
                : q.OrderBy(x => x.ValidUntilUtc).ThenBy(x => x.Id);
        }
        else if (request.SortBy == B2BQuoteSortBy.CompanyName)
        {
            q = request.SortDescending
                ? q.OrderByDescending(x => x.CompanyName).ThenByDescending(x => x.Id)
                : q.OrderBy(x => x.CompanyName).ThenBy(x => x.Id);
        }
        else
        {
            // CreatedAt, also the default when nothing is clicked.
            q = request.SortDescending
                ? q.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
                : q.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id);
        }

        var projectedQuery = q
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
