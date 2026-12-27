using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Catalog.CatalogHome.Queries.GetCatalogHome;

/// <summary>
/// Reads the home page data directly from the database on every request.
/// To cache it (e.g. in Redis), see the example in <see cref="Abstractions.Caching.ICacheService"/>.
/// </summary>
public sealed class GetCatalogHomeQueryHandler(IAppDbContext ctx, TimeProvider timeProvider)
    : IRequestHandler<GetCatalogHomeQuery, GetCatalogHomeQueryDto>
{
    /// <summary>Number of products in the list of best sellers.</summary>
    private const int BestSellersCount = 8;

    /// <summary>Only the sales of the last 90 days count, so the list shows what is popular now.</summary>
    private const int BestSellersDays = 90;

    public async Task<GetCatalogHomeQueryDto> Handle(GetCatalogHomeQuery request, CancellationToken ct)
    {
        var categoryLimit = Math.Clamp(request.CategoryLimit, 1, GetCatalogHomeQuery.MaxCategoryLimit);
        var productLimit = Math.Clamp(request.ProductLimit, 1, GetCatalogHomeQuery.MaxProductLimit);
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var enabledCategories = ctx.ProductCategories
            .AsNoTracking()
            .Where(c => c.IsEnabled);

        // Only products that can be ordered: enabled products in enabled categories.
        var visibleProducts = ctx.Products
            .AsNoTracking()
            .Where(p => p.IsEnabled && p.Category!.IsEnabled);

        var categories = await enabledCategories
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Take(categoryLimit)
            .Select(c => new GetCatalogHomeQueryDtoCategory
            {
                Id = c.Id,
                Name = c.Name
            })
            .ToListAsync(ct);

        var newestProducts = await visibleProducts
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Take(productLimit)
            .Select(p => new GetCatalogHomeQueryDtoProduct
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Price = p.Price,
                // Biggest active discount of the product, its category, its main category or the whole shop.
                DiscountPercent = ctx.Discounts
                    .Where(d => d.IsActive && d.StartsAtUtc <= nowUtc && (d.EndsAtUtc == null || d.EndsAtUtc > nowUtc)
                        && ((d.ProductId == null && d.CategoryId == null)
                            || d.ProductId == p.Id
                            || (d.CategoryId != null
                                && (d.CategoryId == p.CategoryId || d.CategoryId == p.Category!.ParentCategoryId))))
                    .Max(d => (int?)d.Percent) / 100m,
                CategoryId = p.CategoryId,
                CategoryName = p.Category!.Name,
                ImageUrl = p.ImageUrl
            })
            .ToListAsync(ct);

        // The same sales as on the dashboard (paid and not cancelled), but without B2B orders:
        // one company that buys 50 pieces does not mean that a product is popular.
        var bestSellersFromUtc = nowUtc.AddDays(-BestSellersDays);

        var soldItems = ctx.OrderItems
            .AsNoTracking()
            .Where(i => i.Order!.PaidAtUtc >= bestSellersFromUtc
                && i.Order.Status != OrderStatusType.Cancelled
                && i.Order.B2BQuoteId == null);

        // Used products are single pieces, so they cannot be best sellers.
        var bestSellers = await visibleProducts
            .Where(p => p.Condition == ProductCondition.New && soldItems.Any(i => i.ProductId == p.Id))
            .OrderByDescending(p => soldItems.Where(i => i.ProductId == p.Id).Sum(i => i.Quantity))
            .ThenByDescending(p => p.Id)
            .Take(BestSellersCount)
            .Select(p => new GetCatalogHomeQueryDtoProduct
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Price = p.Price,
                // The same discount as for the newest products.
                DiscountPercent = ctx.Discounts
                    .Where(d => d.IsActive && d.StartsAtUtc <= nowUtc && (d.EndsAtUtc == null || d.EndsAtUtc > nowUtc)
                        && ((d.ProductId == null && d.CategoryId == null)
                            || d.ProductId == p.Id
                            || (d.CategoryId != null
                                && (d.CategoryId == p.CategoryId || d.CategoryId == p.Category!.ParentCategoryId))))
                    .Max(d => (int?)d.Percent) / 100m,
                CategoryId = p.CategoryId,
                CategoryName = p.Category!.Name,
                ImageUrl = p.ImageUrl
            })
            .ToListAsync(ct);

        // Active promotions inside their date window (null = no limit on that side).
        var promotions = await ctx.Promotions
            .AsNoTracking()
            .Where(p => p.IsActive
                && (p.StartsAtUtc == null || p.StartsAtUtc <= nowUtc)
                && (p.EndsAtUtc == null || p.EndsAtUtc > nowUtc))
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Id)
            .Select(p => new GetCatalogHomeQueryDtoPromotion
            {
                Id = p.Id,
                Title = p.Title,
                ImageUrl = p.ImageUrl,
                TargetUrl = p.TargetUrl,
                SortOrder = p.SortOrder
            })
            .ToListAsync(ct);

        return new GetCatalogHomeQueryDto
        {
            Categories = categories,
            NewestProducts = newestProducts,
            BestSellers = bestSellers,
            Promotions = promotions,
            Stats = new GetCatalogHomeQueryDtoStats
            {
                TotalCategories = await enabledCategories.CountAsync(ct),
                TotalProducts = await visibleProducts.CountAsync(ct)
            }
        };
    }
}
