namespace Market.Application.Modules.Catalog.Favorites.Queries.List;

public sealed class ListFavoritesQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListFavoritesQuery, PageResult<ListFavoritesQueryDto>>
{
    public async Task<PageResult<ListFavoritesQueryDto>> Handle(ListFavoritesQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the caller's own favorites. A disabled product is hidden, but its row stays,
        // so the product comes back to the list when it is enabled again.
        var projectedQuery = ctx.UserProductFavorites.AsNoTracking()
            .Where(x => x.UserId == userId && x.Product.IsEnabled && x.Product.Category!.IsEnabled)
            // Newest first; ThenByDescending(Id) makes the order stable.
            .OrderByDescending(x => x.FavoritedAt)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListFavoritesQueryDto
            {
                ProductId = x.ProductId,
                Name = x.Product.Name,
                Price = x.Product.Price,
                StockQuantity = x.Product.StockQuantity,
                CategoryName = x.Product.Category!.Name,
                ImageUrl = x.Product.ImageUrl,
                Condition = x.Product.Condition,
                FavoritedAt = x.FavoritedAt
            });

        return await PageResult<ListFavoritesQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
