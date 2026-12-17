namespace Market.Application.Modules.Catalog.Products.Commands.Create;

public class CreateProductCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<CreateProductCommand, int>
{
    public async Task<int> Handle(CreateProductCommand request, CancellationToken ct)
    {
        // Input format (required name, lengths, price, stock) is checked by CreateProductCommandValidator.
        // Rules that need the database are checked here (see ValidationBehavior):
        // missing category → 404, disabled category → 409, duplicate name or SKU → 409.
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

        // Case-insensitive, like the unique index (default SQL Server collation); soft-deleted products
        // are skipped by the global query filter. The unique index stays as the last guard (DbUpdateException → 409).
        // Only new products need a unique name: every used item is different, but two can have the same name.
        var name = request.Name.Trim();
        var normalized = name.ToLower();
        if (request.Condition == ProductCondition.New
            && await ctx.Products.AnyAsync(p => p.Condition == ProductCondition.New && p.Name.ToLower() == normalized, ct))
        {
            throw new MarketConflictException("Proizvod sa ovim nazivom već postoji.");
        }

        var sku = request.Sku.Trim();
        var normalizedSku = sku.ToLower();
        if (await ctx.Products.AnyAsync(p => p.Sku.ToLower() == normalizedSku, ct))
        {
            throw new MarketConflictException("Proizvod sa ovom šifrom (SKU) već postoji.");
        }

        var product = new ProductEntity
        {
            Name = name,
            Description = request.Description?.Trim(),
            Price = request.Price,
            StockQuantity = request.StockQuantity,
            CategoryId = request.CategoryId,
            IsEnabled = request.IsEnabled,
            Brand = request.Brand?.Trim(),
            Sku = sku,
            Condition = request.Condition,
            ConditionGrade = request.ConditionGrade,
            Platform = request.Platform,
            WarrantyMonths = request.WarrantyMonths
        };

        ctx.Products.Add(product);

        // Starting stock is recorded as the first movement of the stock ledger.
        // Set through the navigation, so the product and the movement are saved together.
        if (request.StockQuantity > 0)
        {
            ctx.StockMovements.Add(new StockMovementEntity
            {
                Product = product,
                Type = StockMovementType.Initial,
                Quantity = request.StockQuantity,
                StockAfter = request.StockQuantity,
                CreatedByUserId = currentUser.UserId
            });
        }

        await ctx.SaveChangesAsync(ct);

        return product.Id;
    }
}
