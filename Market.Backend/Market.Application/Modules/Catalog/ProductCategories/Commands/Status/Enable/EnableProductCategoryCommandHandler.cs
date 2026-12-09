namespace Market.Application.Modules.Catalog.ProductCategories.Commands.Status.Enable;

public sealed class EnableProductCategoryCommandHandler(IAppDbContext ctx)
    : IRequestHandler<EnableProductCategoryCommand, Unit>
{
    public async Task<Unit> Handle(EnableProductCategoryCommand request, CancellationToken ct)
    {
        var entity = await ctx.ProductCategories
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if (entity is null)
            throw new MarketNotFoundException($"Kategorija (ID={request.Id}) nije pronađena.");

        // Business rule: a subcategory cannot be enabled while its main category is disabled
        // (the same rule as Disable, seen from the other side). Main categories (no parent) skip this check.
        if (!entity.IsEnabled && entity.ParentCategoryId is not null)
        {
            var parent = await ctx.ProductCategories
                .FirstAsync(x => x.Id == entity.ParentCategoryId, ct);

            if (!parent.IsEnabled)
                throw new MarketBusinessRuleException("category.enable.blocked.parentDisabled",
                    $"Podkategorija {entity.Name} se ne može omogućiti jer je nadređena kategorija {parent.Name} onemogućena.");
        }

        if (!entity.IsEnabled)
        {
            entity.IsEnabled = true;
            await ctx.SaveChangesAsync(ct);
        }

        // If already enabled — nothing changes, idempotent
        return Unit.Value;
    }
}