namespace Market.Application.Modules.Catalog.ProductCategories.Commands.Delete;

public class DeleteProductCategoryCommandHandler(IAppDbContext context, IAppCurrentUser appCurrentUser)
      : IRequestHandler<DeleteProductCategoryCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductCategoryCommand request, CancellationToken cancellationToken)
    {
        // Defense in depth: the endpoint is already protected by the "Admin" policy.
        if (!appCurrentUser.IsAdmin)
            throw new MarketForbiddenException("Samo administrator može brisati kategorije.");

        var category = await context.ProductCategories
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (category is null)
            throw new MarketNotFoundException("Kategorija nije pronađena.");

        // Soft delete never reaches the database as DELETE, so the FK (Restrict) cannot protect us here.
        // The rule has to be checked in code: a category that still has (non-deleted) products cannot be deleted.
        var hasProducts = await context.Products
            .AnyAsync(p => p.CategoryId == category.Id, cancellationToken);

        if (hasProducts)
            throw new MarketConflictException(
                $"Kategorija {category.Name} se ne može obrisati jer sadrži proizvode. " +
                "Premjestite proizvode u drugu kategoriju ili onemogućite kategoriju.");

        // Rule: a category with subcategories cannot be deleted, otherwise "RAM" would point to a deleted parent.
        // Same reason as above: the FK (Restrict) does not see soft delete, so the rule is checked here.
        var hasSubcategories = await context.ProductCategories
            .AnyAsync(x => x.ParentCategoryId == category.Id, cancellationToken);

        if (hasSubcategories)
            throw new MarketConflictException(
                $"Kategorija {category.Name} se ne može obrisati jer ima podkategorije. " +
                "Prvo obrišite podkategorije ili ih premjestite u drugu kategoriju.");

        // Rule: a category used in a buyback request cannot be deleted, the request would point to a deleted category.
        var hasBuybackRequests = await context.BuybackRequests
            .AnyAsync(x => x.ProductCategoryId == category.Id, cancellationToken);

        if (hasBuybackRequests)
            throw new MarketConflictException(
                $"Kategorija {category.Name} se ne može obrisati jer postoje zahtjevi za otkup u njoj. " +
                "Umjesto toga je onemogućite.");

        // Discounts of this category are deleted too, otherwise they would point to a deleted category.
        var discounts = await context.Discounts
            .Where(x => x.CategoryId == category.Id)
            .ToListAsync(cancellationToken);

        context.Discounts.RemoveRange(discounts);
        context.ProductCategories.Remove(category);
        await context.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
