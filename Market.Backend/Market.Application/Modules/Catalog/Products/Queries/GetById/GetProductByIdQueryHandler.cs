namespace Market.Application.Modules.Catalog.Products.Queries.GetById;

public class GetProductByIdQueryHandler(IAppDbContext context, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetProductByIdQuery, GetProductByIdQueryDto>
{
    public async Task<GetProductByIdQueryDto> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var q = context.Products
            .Where(c => c.Id == request.Id);

        // Same visibility rule as the product list: only the administrator sees disabled products
        // and products in disabled categories; for everyone else they do not exist (404).
        if (!currentUser.IsAdmin)
        {
            q = q.Where(x => x.IsEnabled && x.Category!.IsEnabled);
        }

        // Null for a visitor who is not logged in: then the product is not a favorite.
        var userId = currentUser.UserId;
        var isAdmin = currentUser.IsAdmin;
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var dto = await q
            .Select(x => new GetProductByIdQueryDto
            {
                Id = x.Id,
                Name = x.Name,
                IsEnabled = x.IsEnabled,
                Description = x.Description,
                Price = x.Price,
                // The biggest discount that applies now: for this product, its category, its main category or the whole shop.
                // "CategoryId != null" is needed: a main category has no parent, and EF treats null == null as true.
                // The cast to int? gives null (not an error) when no discount applies.
                DiscountPercent = context.Discounts
                    .Where(d => d.IsActive
                        && d.StartsAtUtc <= nowUtc
                        && (d.EndsAtUtc == null || d.EndsAtUtc > nowUtc)
                        && ((d.ProductId == null && d.CategoryId == null)
                            || d.ProductId == x.Id
                            || (d.CategoryId != null
                                && (d.CategoryId == x.CategoryId || d.CategoryId == x.Category!.ParentCategoryId))))
                    .Max(d => (int?)d.Percent) / 100m,
                StockQuantity = x.StockQuantity,
                CategoryName = x.Category!.Name,
                CategoryId = x.CategoryId,
                ImageUrl = x.ImageUrl,
                Brand = x.Brand,
                Sku = x.Sku,
                Condition = x.Condition,
                ConditionGrade = x.ConditionGrade,
                Platform = x.Platform,
                WarrantyMonths = x.WarrantyMonths,
                // Calculated by the database; the cast to double? gives null (not an error) without reviews.
                AverageRating = x.Reviews.Average(r => (double?)r.Rating),
                ReviewCount = x.Reviews.Count(),
                IsFavorite = x.FavoritedByUsers.Any(f => f.UserId == userId),
                Images = x.Images
                    .OrderByDescending(i => i.IsMain)
                    .ThenBy(i => i.Id)
                    .Select(i => new GetProductByIdQueryImageDto
                    {
                        Id = i.Id,
                        ImageUrl = i.ImageUrl,
                        IsMain = i.IsMain
                    })
                    .ToList(),
                Specifications = x.Specifications
                    .OrderBy(s => s.Id)
                    .Select(s => new GetProductByIdQuerySpecificationDto
                    {
                        Id = s.Id,
                        Name = s.Name,
                        Value = s.Value
                    })
                    .ToList(),
                // Disabled options are visible only to the administrator, who can enable them again.
                Variants = x.Variants
                    .Where(v => isAdmin || v.IsEnabled)
                    .OrderBy(v => v.Id)
                    .Select(v => new GetProductByIdQueryVariantDto
                    {
                        Id = v.Id,
                        Name = v.Name,
                        Sku = v.Sku,
                        Price = v.Price,
                        IsEnabled = v.IsEnabled,
                        StockQuantity = v.StockQuantity,
                        Attributes = v.Attributes
                            .OrderBy(a => a.Id)
                            .Select(a => new GetProductByIdQueryVariantAttributeDto
                            {
                                Id = a.Id,
                                Name = a.Name,
                                Value = a.Value
                            })
                            .ToList()
                    })
                    .ToList(),
                // Through the join table to the tag itself: the client gets the tag id, not the link id.
                Tags = x.ProductTags
                    .OrderBy(pt => pt.Tag.Name)
                    .Select(pt => new GetProductByIdQueryTagDto
                    {
                        Id = pt.TagId,
                        Name = pt.Tag.Name
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (dto == null)
        {
            throw new MarketNotFoundException($"Proizvod (ID={request.Id}) nije pronađen.");
        }

        // An option has its own price, but the discount is the one of the product.
        foreach (var variant in dto.Variants)
        {
            variant.FinalPrice = variant.Price
                - Math.Round(variant.Price * (dto.DiscountPercent ?? 0m), 2, MidpointRounding.AwayFromZero);
        }

        return dto;
    }
}
