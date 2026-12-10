namespace Market.Application.Modules.Catalog.ProductCategories.Commands.Create;

public class CreateProductCategoryCommandHandler(IAppDbContext context)
    : IRequestHandler<CreateProductCategoryCommand, int>
{
    public async Task<int> Handle(CreateProductCategoryCommand request, CancellationToken cancellationToken)
    {
        // Input format (required name, max length) is checked by CreateProductCategoryCommandValidator.
        var normalized = request.Name.Trim();

        // Check if a category with the same name already exists (case-insensitive).
        bool exists = await context.ProductCategories
            .AnyAsync(x => x.Name.ToLower() == normalized.ToLower(), cancellationToken);

        if (exists)
        {
            throw new MarketConflictException($"Kategorija sa nazivom {normalized} već postoji.");
        }

        // Subcategory rules (only when a parent is chosen). They need the database, so they live here,
        // not in the validator.
        if (request.ParentCategoryId is not null)
        {
            var parent = await context.ProductCategories
                .FirstOrDefaultAsync(x => x.Id == request.ParentCategoryId, cancellationToken);

            // Rule 1: the parent must exist (404).
            if (parent is null)
                throw new MarketNotFoundException($"Nadređena kategorija (ID={request.ParentCategoryId}) nije pronađena.");

            // Rule 2: only two levels. The parent must be a main category, not a subcategory itself
            // (no "RAM → DDR5 → Kingston").
            if (parent.ParentCategoryId is not null)
                throw new MarketBusinessRuleException("category.parent.isSubcategory",
                    $"Kategorija {parent.Name} je podkategorija i ne može imati svoje podkategorije.");

            // Rule 3: an enabled subcategory cannot sit under a disabled parent,
            // otherwise its products would still be sold while the main category is switched off.
            if (request.IsEnabled && !parent.IsEnabled)
                throw new MarketBusinessRuleException("category.parent.disabled",
                    $"Nadređena kategorija {parent.Name} je onemogućena, pa aktivna podkategorija ne može biti ispod nje.");
        }

        var category = new ProductCategoryEntity
        {
            Name = normalized,
            IsEnabled = request.IsEnabled,
            ParentCategoryId = request.ParentCategoryId
        };

        context.ProductCategories.Add(category);
        await context.SaveChangesAsync(cancellationToken);

        return category.Id;
    }
}
