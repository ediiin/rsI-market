namespace Market.Application.Modules.Identity.UserAddresses.Queries.GetById;

public sealed class GetUserAddressByIdQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<GetUserAddressByIdQuery, GetUserAddressByIdQueryDto>
{
    public async Task<GetUserAddressByIdQueryDto> Handle(GetUserAddressByIdQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        return await ctx.UserAddresses
            .AsNoTracking()
            .Where(x => x.Id == request.Id && x.MarketUserId == userId)
            .Select(x => new GetUserAddressByIdQueryDto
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
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException($"Adresa (ID={request.Id}) nije pronađena.");
    }
}
