namespace Market.Application.Modules.Catalog.Discounts.Queries.GetById;

public sealed class GetDiscountByIdQueryHandler(IAppDbContext ctx) : IRequestHandler<GetDiscountByIdQuery, GetDiscountByIdQueryDto>
{
    public async Task<GetDiscountByIdQueryDto> Handle(GetDiscountByIdQuery request, CancellationToken ct)
    {
        var discount = await ctx.Discounts
            .AsNoTracking()
            .Where(x => x.Id == request.Id)
            .Select(x => new GetDiscountByIdQueryDto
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
                IsActive = x.IsActive,
            })
            .FirstOrDefaultAsync(ct);

        if(discount is null)
            throw new MarketNotFoundException($"Popust (ID={request.Id}) nije pronađen.");

        return discount;
    }
}
