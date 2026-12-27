namespace Market.Application.Modules.Catalog.Products.Queries.List;

public sealed class ListProductsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
        : IRequestHandler<ListProductsQuery, PageResult<ListProductsQueryDto>>
{
    public async Task<PageResult<ListProductsQueryDto>> Handle(
        ListProductsQuery request, CancellationToken ct)
    {
        var q = ctx.Products.AsNoTracking();

        // Null for a visitor who is not logged in: then no product is a favorite.
        var userId = currentUser.UserId;
        var isAdmin = currentUser.IsAdmin;
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        // Set by the administrator in the shop settings.
        var lowStockThreshold = await ctx.ShopSettings.Select(x => x.LowStockThreshold).SingleAsync(ct);

        // Visitors and customers see only what can be ordered: enabled products in enabled categories.
        // The administrator sees everything (the admin product list also shows disabled products).
        if (!currentUser.IsAdmin)
        {
            q = q.Where(x => x.IsEnabled && x.Category!.IsEnabled);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.Trim().ToLower();
            q = q.Where(x => x.Name.ToLower().Contains(searchTerm));
        }

        if (request.CategoryId is not null)
        {
            // A main category also shows the products of its subcategories
            // ("PC komponente" lists RAM, graphics cards and SSDs together).
            q = q.Where(x => x.CategoryId == request.CategoryId || x.Category!.ParentCategoryId == request.CategoryId);
        }

        if (request.Condition is not null)
        {
            q = q.Where(x => x.Condition == request.Condition);
        }

        if (request.Platform is not null)
        {
            q = q.Where(x => x.Platform == request.Platform);
        }

        // Each tag adds one more condition (AND), so the product must have all selected tags.
        foreach (var tagId in request.TagIds)
        {
            q = q.Where(x => x.ProductTags.Any(pt => pt.TagId == tagId));
        }

        // The validator guarantees that name and value come together.
        if (!string.IsNullOrWhiteSpace(request.AttributeName) && !string.IsNullOrWhiteSpace(request.AttributeValue))
        {
            var attributeName = request.AttributeName.Trim().ToLower();
            var attributeValue = request.AttributeValue.Trim().ToLower();

            // One matching option is enough. Customers cannot choose a disabled option, so it does not count for them.
            q = q.Where(x => x.Variants.Any(v => (isAdmin || v.IsEnabled)
                && v.Attributes.Any(a => a.Name.ToLower() == attributeName && a.Value.ToLower() == attributeValue)));
        }

        // Used products are left out: they are normally a single piece, so all of them would be here.
        if (request.OnlyLowStock)
        {
            q = q.Where(x => x.Condition == ProductCondition.New && x.StockQuantity <= lowStockThreshold);
        }

        // ThenBy(Id) makes the order stable (Name is not unique), so paging never skips or repeats rows.
        var projectedQuery = q.OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Select(x => new ListProductsQueryDto
            {
                Id = x.Id,
                Name = x.Name,
                IsEnabled = x.IsEnabled,
                Description = x.Description,
                Price = x.Price,
                // The biggest discount that applies now: for this product, its category, its main category or the whole shop.
                // "CategoryId != null" is needed: a main category has no parent, and EF treats null == null as true.
                // The cast to int? gives null (not an error) when no discount applies.
                DiscountPercent = ctx.Discounts
                    .Where(d => d.IsActive
                        && d.StartsAtUtc <= nowUtc
                        && (d.EndsAtUtc == null || d.EndsAtUtc > nowUtc)
                        && ((d.ProductId == null && d.CategoryId == null)
                            || d.ProductId == x.Id
                            || (d.CategoryId != null
                                && (d.CategoryId == x.CategoryId || d.CategoryId == x.Category!.ParentCategoryId))))
                    .Max(d => (int?)d.Percent) / 100m,
                StockQuantity = x.StockQuantity,
                IsLowStock = x.Condition == ProductCondition.New && x.StockQuantity <= lowStockThreshold,
                CategoryName = x.Category!.Name,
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
                IsFavorite = x.FavoritedByUsers.Any(f => f.UserId == userId)
            });

        // The price the customer pays, with the discount from above. The same calculation as FinalPrice in the DTO,
        // which exists only in C#, so the database cannot filter by it. SQL Server also rounds 0.005 up.
        if (request.MinPrice is not null)
        {
            projectedQuery = projectedQuery
                .Where(x => x.Price - Math.Round(x.Price * (x.DiscountPercent ?? 0m), 2) >= request.MinPrice);
        }

        if (request.MaxPrice is not null)
        {
            projectedQuery = projectedQuery
                .Where(x => x.Price - Math.Round(x.Price * (x.DiscountPercent ?? 0m), 2) <= request.MaxPrice);
        }

        return await PageResult<ListProductsQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
