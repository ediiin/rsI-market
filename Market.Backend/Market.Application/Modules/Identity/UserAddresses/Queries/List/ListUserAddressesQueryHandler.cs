namespace Market.Application.Modules.Identity.UserAddresses.Queries.List;

public sealed class ListUserAddressesQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListUserAddressesQuery, PageResult<ListUserAddressesQueryDto>>
{
    public async Task<PageResult<ListUserAddressesQueryDto>> Handle(ListUserAddressesQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var q = ctx.UserAddresses
            .AsNoTracking()
            .Where(x => x.MarketUserId == userId);

        var search = request.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(search))
        {
            q = q.Where(x =>
                x.Label.ToLower().Contains(search) ||
                x.RecipientName.ToLower().Contains(search) ||
                x.Street.ToLower().Contains(search) ||
                x.City.ToLower().Contains(search));
        }

        // Default address first; ThenBy(Id) keeps paging stable.
        var projected = q
            .OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.Label)
            .ThenBy(x => x.Id)
            .Select(x => new ListUserAddressesQueryDto
            {
                Id = x.Id,
                Label = x.Label,
                RecipientName = x.RecipientName,
                Phone = x.Phone,
                Street = x.Street,
                City = x.City,
                PostalCode = x.PostalCode,
                Country = x.Country,
                IsDefault = x.IsDefault
            });

        return await PageResult<ListUserAddressesQueryDto>.FromQueryableAsync(projected, request.Paging, ct);
    }
}
