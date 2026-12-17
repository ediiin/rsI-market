namespace Market.Application.Modules.Catalog.Products.Commands.Update;

public sealed class UpdateProductCommandHandler(IAppDbContext ctx)
            : IRequestHandler<UpdateProductCommand, Unit>
{
    public async Task<Unit> Handle(UpdateProductCommand request, CancellationToken ct)
    {
        // Input format (required name, lengths, price) is checked by UpdateProductCommandValidator.
        // Stock is not changed here: it changes only through stock movements (POST /Products/{id}/stock-movements).
        // Rules that need the database are checked here (see ValidationBehavior):
        // missing product → 404, duplicate name or SKU → 409, missing category → 404, disabled category → 409.
        var entity = await ctx.Products
            .Where(x => x.Id == request.Id)
            .FirstOrDefaultAsync(ct);

        if (entity is null)
            throw new MarketNotFoundException($"Proizvod (ID={request.Id}) nije pronađen.");

        // Case-insensitive and the product itself is skipped; soft-deleted products are skipped by the global
        // query filter. The unique index stays as the last guard (DbUpdateException → 409).
        // Only new products need a unique name: every used item is different, but two can have the same name.
        var name = request.Name.Trim();
        var normalized = name.ToLower();
        if (request.Condition == ProductCondition.New
            && await ctx.Products.AnyAsync(p => p.Id != request.Id
                && p.Condition == ProductCondition.New
                && p.Name.ToLower() == normalized, ct))
            throw new MarketConflictException("Proizvod sa ovim nazivom već postoji.");

        var sku = request.Sku.Trim();
        var normalizedSku = sku.ToLower();
        if (await ctx.Products.AnyAsync(p => p.Id != request.Id && p.Sku.ToLower() == normalizedSku, ct))
            throw new MarketConflictException("Proizvod sa ovom šifrom (SKU) već postoji.");

        var productCategory = await ctx.ProductCategories
          .Where(x => x.Id == request.CategoryId)
          .FirstOrDefaultAsync(ct);

        if (productCategory is null)
        {
            throw new MarketNotFoundException($"Kategorija (ID={request.CategoryId}) nije pronađena.");
        }

        if (!productCategory.IsEnabled)
        {
            throw new MarketBusinessRuleException("product.category.disabled",
                $"Kategorija {productCategory.Name} je onemogućena i ne može se dodijeliti proizvodu.");
        }

        entity.Name = name;
        entity.Description = request.Description?.Trim();
        entity.Price = request.Price;
        entity.CategoryId = request.CategoryId;
        entity.IsEnabled = request.IsEnabled;
        entity.Brand = request.Brand?.Trim();
        entity.Sku = sku;
        entity.Condition = request.Condition;
        entity.ConditionGrade = request.ConditionGrade;
        entity.Platform = request.Platform;
        entity.WarrantyMonths = request.WarrantyMonths;

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
