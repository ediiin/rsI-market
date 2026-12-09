namespace Market.Application.Modules.Catalog.ProductCategories.Commands.Update;

public sealed class UpdateProductCategoryCommandHandler(IAppDbContext ctx)
            : IRequestHandler<UpdateProductCategoryCommand, Unit>
{
    public async Task<Unit> Handle(UpdateProductCategoryCommand request, CancellationToken ct)
    {
        var entity = await ctx.ProductCategories
            .Where(x => x.Id == request.Id)
            .FirstOrDefaultAsync(ct);

        if (entity is null)
            throw new MarketNotFoundException($"Kategorija (ID={request.Id}) nije pronađena.");

        var normalized = request.Name.Trim();

        // Check for duplicate name (case-insensitive, except for the same ID)
        var exists = await ctx.ProductCategories
            .AnyAsync(x => x.Id != request.Id && x.Name.ToLower() == normalized.ToLower(), ct);

        if (exists)
        {
            throw new MarketConflictException($"Kategorija sa nazivom {normalized} već postoji.");
        }

        // Subcategory rules (only when a parent is chosen). They need the database, so they live here, not in the validator.
        // ("Not its own parent" needs no database and is checked by UpdateProductCategoryCommandValidator.)
        if (request.ParentCategoryId is not null)
        {
            var parent = await ctx.ProductCategories
                .FirstOrDefaultAsync(x => x.Id == request.ParentCategoryId, ct);

            // Rule 1: the parent must exist (404).
            if (parent is null)
                throw new MarketNotFoundException($"Nadređena kategorija (ID={request.ParentCategoryId}) nije pronađena.");

            // Rule 2: only two levels. The parent must be a main category, not a subcategory itself
            // (no "RAM → DDR5 → Kingston").
            if (parent.ParentCategoryId is not null)
                throw new MarketBusinessRuleException("category.parent.isSubcategory",
                    $"Kategorija {parent.Name} je podkategorija i ne može imati svoje podkategorije.");

            // Rule 3: a category that already has subcategories cannot become a subcategory,
            // otherwise its subcategories would end up on a third level.
            var hasSubcategories = await ctx.ProductCategories
                .AnyAsync(x => x.ParentCategoryId == entity.Id, ct);

            if (hasSubcategories)
                throw new MarketBusinessRuleException("category.parent.hasSubcategories",
                    $"Kategorija {entity.Name} ima podkategorije i ne može postati podkategorija.");

            // Rule 4: an enabled subcategory cannot sit under a disabled parent,
            // otherwise its products would still be sold while the main category is switched off.
            if (request.IsEnabled && !parent.IsEnabled)
                throw new MarketBusinessRuleException("category.parent.disabled",
                    $"Nadređena kategorija {parent.Name} je onemogućena, pa aktivna podkategorija ne može biti ispod nje.");
        }

        // Same business rules as DisableProductCategoryCommandHandler: a category with active products
        // or active subcategories cannot be disabled.
        if (entity.IsEnabled && !request.IsEnabled)
        {
            var hasActiveProducts = await ctx.Products
                .AnyAsync(p => p.CategoryId == entity.Id && p.IsEnabled, ct);

            if (hasActiveProducts)
                throw new MarketBusinessRuleException("category.disable.blocked.activeProducts",
                    $"Kategorija {entity.Name} se ne može onemogućiti jer sadrži aktivne proizvode.");

            var hasActiveSubcategories = await ctx.ProductCategories
                .AnyAsync(x => x.ParentCategoryId == entity.Id && x.IsEnabled, ct);

            if (hasActiveSubcategories)
                throw new MarketBusinessRuleException("category.disable.blocked.activeSubcategories",
                    $"Kategorija {entity.Name} se ne može onemogućiti jer ima aktivne podkategorije.");
        }

        entity.Name = normalized;
        entity.IsEnabled = request.IsEnabled;
        entity.ParentCategoryId = request.ParentCategoryId;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
